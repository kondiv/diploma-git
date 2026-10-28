set -e
mkdir /tmp/import-tests
cp -a /tests/. /tmp/import-tests/
cp /app/DiplomaGit.Infrastructure.dll /tmp/import-tests/
cp /app/DiplomaGit.Application.dll /tmp/import-tests/
cp /app/DiplomaGit.Domain.dll /tmp/import-tests/
dotnet vstest /tmp/import-tests/DiplomaGit.UnitTests.dll --TestCaseFilter:FullyQualifiedName~LocalImportDiagnosticTests
