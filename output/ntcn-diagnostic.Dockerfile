FROM diplomagit:latest
USER root
COPY --from=mcr.microsoft.com/dotnet/sdk:10.0 /usr/share/dotnet/sdk /usr/share/dotnet/sdk
ENTRYPOINT ["dotnet"]
