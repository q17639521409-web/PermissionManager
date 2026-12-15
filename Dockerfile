# 构建
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Directory.Packages.props nuget.config ./
COPY src/PermissionManagerWebAPI.Domain/PermissionManagerWebAPI.Domain.csproj src/PermissionManagerWebAPI.Domain/
COPY src/PermissionManagerWebAPI.Application/PermissionManagerWebAPI.Application.csproj src/PermissionManagerWebAPI.Application/
COPY src/PermissionManagerWebAPI.WebApi/PermissionManagerWebAPI.WebApi.csproj src/PermissionManagerWebAPI.WebApi/
RUN dotnet restore src/PermissionManagerWebAPI.WebApi/PermissionManagerWebAPI.WebApi.csproj

COPY . .
RUN dotnet publish src/PermissionManagerWebAPI.WebApi/PermissionManagerWebAPI.WebApi.csproj -c Release -o /app/publish --no-restore

# 运行
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:19103
EXPOSE 19103
ENTRYPOINT ["dotnet", "PermissionManagerWebAPI.WebApi.dll"]