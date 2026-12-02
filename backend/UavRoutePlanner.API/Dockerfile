FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["UavRoutePlanner.API/UavRoutePlanner.API.csproj", "UavRoutePlanner.API/"]
COPY ["UavRoutePlanner.BLL/UavRoutePlanner.BLL.csproj", "UavRoutePlanner.BLL/"]
COPY ["UavRoutePlanner.DAL/UavRoutePlanner.DAL.csproj", "UavRoutePlanner.DAL/"]
RUN dotnet restore "UavRoutePlanner.API/UavRoutePlanner.API.csproj"
COPY . .
WORKDIR "/src/UavRoutePlanner.API"
RUN dotnet build "UavRoutePlanner.API.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "UavRoutePlanner.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "UavRoutePlanner.API.dll"]