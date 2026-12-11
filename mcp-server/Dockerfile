# Builds and tests the server: docker build --target test .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore SysAid.Mcp.slnx
RUN dotnet build SysAid.Mcp.slnx --configuration Release --no-restore

FROM build AS test
RUN dotnet test SysAid.Mcp.slnx --configuration Release --no-build
