FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5000

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["TempMonitor.Api.csproj", "."]
RUN dotnet restore "TempMonitor.Api.csproj"
COPY . .
RUN dotnet build "TempMonitor.Api.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "TempMonitor.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

ENV ASPNETCORE_URLS=http://+:5000
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "TempMonitor.Api.dll"]