FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY AroundMe/AroundMe.csproj AroundMe/
RUN dotnet restore AroundMe/AroundMe.csproj
COPY AroundMe/ AroundMe/
RUN dotnet publish AroundMe/AroundMe.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "AroundMe.dll"]
