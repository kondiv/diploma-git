using System.IdentityModel.Tokens.Jwt;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Contracts.Invitations.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Application.Users.Mappings;
using DiplomaGit.Application.Users.Errors;
using DiplomaGit.Application.Users.Services;
using DiplomaGit.Application.Users.Validation;
using DiplomaGit.Authentication;
using DiplomaGit.Controllers;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using DiplomaGit.Notifications;
using ErrorOr;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Integration;

/// <summary>Real HTTP, JWT middleware and WebSocket hub. Repository boundaries are substituted; no external services.</summary>
public sealed class BackendRealtimeIntegrationTests
{
    [Fact]
    public async Task HttpRequiresVerifiedClaimAndHubRoutesInvalidationsOnlyToAuthenticatedRecipients()
    {
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("integration-test-key-with-at-least-32-bytes-long"));
        // Arrange
        var users = new ConcurrentDictionary<string, User>();
        var userRepository = new Mock<IUserRepository>();
        userRepository.Setup(x => x.GetByIdentityAsync("integration", It.IsAny<string>(), true, It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, string subject, bool _, CancellationToken _) => users.GetValueOrDefault(subject));
        userRepository.Setup(x => x.Add(It.IsAny<User>())).Callback<User>(user => users[user.IdentitySubject] = user);
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<Success>)Result.Success);
        var groups = new Mock<IGroupRepository>();
        Group? storedGroup = null;
        groups.Setup(x => x.Add(It.IsAny<Group>())).Callback<Group>(group => storedGroup = group);
        groups.Setup(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), false, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, Guid userId, bool _, CancellationToken _) =>
                storedGroup?.Id == id ? new GroupContext(userId, storedGroup) : null);
        groups.Setup(x => x.GetMemberProfilesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) => (IReadOnlyDictionary<Guid, PublicUserProfile>)users.Values
                .Where(user => ids.Contains(user.Id)).ToDictionary(user => user.Id, UserMapper.ToPublicProfile));
        var profiles = new Mock<IUserService>();
        profiles.Setup(x => x.GetAvatarAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => users.Values.Any(user => user.Id == id && user.AvatarKey != null)
                ? (ErrorOr<AvatarFile>)new AvatarFile([1, 2, 3], "image/png", "etag") : UserErrors.AvatarNotFound(id));
        var invitations = new Mock<IInvitationService>();
        var connectionsReady = 0;
        invitations.Setup(x => x.ListIncomingAsync(It.IsAny<CancellationToken>()))
            .Callback(() => Interlocked.Increment(ref connectionsReady))
            .ReturnsAsync((ErrorOr<IReadOnlyCollection<InvitationResponse>>)Array.Empty<InvitationResponse>());

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Services.AddSingleton(userRepository.Object);
        builder.Services.AddSingleton(unitOfWork.Object);
        builder.Services.AddSingleton(groups.Object);
        builder.Services.AddSingleton(profiles.Object);
        builder.Services.AddSingleton(invitations.Object);
        builder.Services.AddScoped<ICurrentUserProvider, CurrentUserProvider>();
        builder.Services.AddScoped<ICurrentIdentityProvider, ClaimsCurrentIdentityProvider>();
        builder.Services.AddScoped<IGroupService, GroupService>();
        builder.Services.AddValidatorsFromAssemblyContaining<ExternalIdentityValidator>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new()
            {
                ValidIssuer = "integration", ValidAudience = "integration", IssuerSigningKey = signingKey,
                ValidateIssuer = true, ValidateAudience = true, ValidateIssuerSigningKey = true, ValidateLifetime = true
            };
        });
        builder.Services.AddAuthorization();
        builder.Services.AddSignalR();
        builder.Services.AddControllers().AddApplicationPart(typeof(GroupsController).Assembly);
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapNotificationEndpoints();
        await app.StartAsync();
        try
        {
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient { BaseAddress = new(address) };
            // Act / Assert: real HTTP authentication and the application email invariant.
            using var anonymous = await http.PostAsJsonAsync("api/v1/groups", new CreateGroupRequest { Name = "Denied" });
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

            foreach (var verified in new bool?[] { null, false })
            {
                http.DefaultRequestHeaders.Authorization = new("Bearer", Token("sender", verified));
                http.DefaultRequestHeaders.Remove("X-User-Email-Verified");
                http.DefaultRequestHeaders.Add("X-User-Email-Verified", "true");
                using var denied = await http.PostAsJsonAsync("api/v1/groups", new CreateGroupRequest { Name = "Denied" });
                Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
                var problem = await denied.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Contains("User.EmailVerificationRequired", problem.ToString());
            }
            groups.Verify(x => x.Add(It.IsAny<Group>()), Times.Never);
            http.DefaultRequestHeaders.Authorization = new("Bearer", Token("sender", true));
            using var allowed = await http.PostAsJsonAsync("api/v1/groups", new CreateGroupRequest { Name = "Allowed" });
            Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
            groups.Verify(x => x.Add(It.IsAny<Group>()), Times.Once);

            var websocketUrl = new UriBuilder(address) { Scheme = "ws", Path = NotificationEndpoints.HubPath }.Uri;
            using var sender = await ConnectAsync("sender");
            using var recipient = await ConnectAsync("recipient");
            using var outsider = await ConnectAsync("outsider");

            // Arrange: another account opens a group after its administrator updated an avatar.
            users["sender"].SetAvatar("users/sender/avatars/first.png");
            storedGroup!.AddMember(users["sender"].Id, users["recipient"].Id);
            http.DefaultRequestHeaders.Authorization = new("Bearer", Token("recipient", true));
            // Act
            var viewedGroup = await http.GetFromJsonAsync<GroupDetailsResponse>($"api/v1/groups/{storedGroup.Id}");
            var avatarUrl = viewedGroup!.Members.Single(member => member.UserId == users["sender"].Id).AvatarUrl;
            using var avatar = await http.GetAsync(avatarUrl);
            users["sender"].RemoveAvatar();
            var afterRemoval = await http.GetFromJsonAsync<GroupDetailsResponse>($"api/v1/groups/{storedGroup.Id}");
            using var removedAvatar = await http.GetAsync(avatarUrl);
            // Assert: the second account can fetch the URL, then sees removal without cached content.
            Assert.Equal(HttpStatusCode.OK, avatar.StatusCode);
            Assert.Equal(new byte[] { 1, 2, 3 }, await avatar.Content.ReadAsByteArrayAsync());
            Assert.Equal("no-store", avatar.Headers.CacheControl!.ToString());
            Assert.Null(afterRemoval!.Members.Single(member => member.UserId == users["sender"].Id).AvatarUrl);
            Assert.Equal(HttpStatusCode.NotFound, removedAvatar.StatusCode);
            Assert.Equal("no-store", removedAvatar.Headers.CacheControl!.ToString());

            var hub = app.Services.GetRequiredService<IHubContext<NotificationsHub>>();
            var change = new StateChangedEvent(Guid.CreateVersion7(), "Group", DateTime.UtcNow);
            // Act: deliver through the actual SignalR hub to two selected local accounts.
            await hub.Clients.Groups(NotificationsHub.UserGroup(users["sender"].Id), NotificationsHub.UserGroup(users["recipient"].Id))
                .SendAsync("StateChanged", change);
            foreach (var socket in new[] { sender, recipient })
            {
                // Assert
                var message = await ReceiveAsync(socket, TimeSpan.FromSeconds(5));
                Assert.Contains("StateChanged", message);
                Assert.Contains(change.Id.ToString(), message);
                Assert.DoesNotContain("groupId", message);
                Assert.DoesNotContain("email", message);
            }
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ReceiveAsync(outsider, TimeSpan.FromMilliseconds(250)));

            async Task<ClientWebSocket> ConnectAsync(string subject)
            {
                var expectedConnections = Volatile.Read(ref connectionsReady) + 1;
                var socket = new ClientWebSocket();
                socket.Options.SetRequestHeader("Authorization", $"Bearer {Token(subject, true)}");
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await socket.ConnectAsync(websocketUrl, timeout.Token);
                await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"), WebSocketMessageType.Text, true, timeout.Token);
                var handshake = await ReceiveAsync(socket, TimeSpan.FromSeconds(5));
                Assert.Contains("{}", handshake);
                // OnConnected must have bound the local user before the first delivery.
                while (Volatile.Read(ref connectionsReady) < expectedConnections)
                    await Task.Delay(10, timeout.Token);
                return socket;
            }
        }
        finally { await app.StopAsync(); }

        string Token(string subject, bool? verified)
        {
            var claims = new List<Claim> { new("sub", subject), new("preferred_username", subject), new("email", $"{subject}@example.com") };
            if (verified.HasValue) claims.Add(new("email_verified", verified.Value ? "true" : "false"));
            return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("integration", "integration", claims,
                expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: new(signingKey, SecurityAlgorithms.HmacSha256)));
        }
    }

    private static async Task<string> ReceiveAsync(ClientWebSocket socket, TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        var buffer = new byte[8192];
        var message = new StringBuilder();
        do
        {
            var result = await socket.ReceiveAsync(buffer.AsMemory(), cancellation.Token);
            message.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
            if (result.EndOfMessage && message.ToString().Contains('\u001e')) return message.ToString();
        } while (true);
    }
}
