FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/Library.Contracts/Library.Contracts.csproj", "src/Library.Contracts/"]
COPY ["src/Library.Data/Library.Data.csproj", "src/Library.Data/"]
COPY ["src/Library.Worker/Library.Worker.csproj", "src/Library.Worker/"]
RUN dotnet restore "src/Library.Worker/Library.Worker.csproj"

COPY src/ src/
WORKDIR "/src/src/Library.Worker"
RUN dotnet publish "Library.Worker.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet", "Library.Worker.dll"]
