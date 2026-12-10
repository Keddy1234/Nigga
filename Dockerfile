FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Hotel.Dominio/Hotel.Dominio.csproj Hotel.Dominio/
COPY Hotel.AccesoDatos/Hotel.AccesoDatos.csproj Hotel.AccesoDatos/
COPY Hotel.LogicaNegocios/Hotel.LogicaNegocios.csproj Hotel.LogicaNegocios/
COPY Hotel.Api/Hotel.Api.csproj Hotel.Api/
RUN dotnet restore Hotel.Api/Hotel.Api.csproj

COPY Hotel.Dominio/ Hotel.Dominio/
COPY Hotel.AccesoDatos/ Hotel.AccesoDatos/
COPY Hotel.LogicaNegocios/ Hotel.LogicaNegocios/
COPY Hotel.Api/ Hotel.Api/
RUN dotnet publish Hotel.Api/Hotel.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Hotel.Api.dll"]
