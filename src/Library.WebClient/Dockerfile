FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/Library.Contracts/Library.Contracts.csproj", "src/Library.Contracts/"]
COPY ["src/Library.WebClient/Library.WebClient.csproj", "src/Library.WebClient/"]
RUN dotnet restore "src/Library.WebClient/Library.WebClient.csproj"

COPY src/ src/
WORKDIR "/src/src/Library.WebClient"
RUN dotnet publish "Library.WebClient.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Library.WebClient.dll"]
