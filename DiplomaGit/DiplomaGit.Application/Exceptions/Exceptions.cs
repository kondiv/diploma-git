namespace DiplomaGit.Application.Exceptions;

public sealed class NotFoundException(string message) : Exception(message);

public sealed class ForbiddenAccessException(string message) : Exception(message);