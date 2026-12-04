# Imagem da API do Fôlego. Montar a partir da raiz do repositório:
#   docker build -f api/Dockerfile -t folego-api .
# A mesma imagem serve para a API, para o job "migrar" e para o job "processar-lembretes" (muda só o comando).

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restaurar primeiro só com o .csproj: enquanto os pacotes não mudam, essa camada fica em cache.
COPY global.json ./
COPY api/Folego.Api/Folego.Api.csproj api/Folego.Api/
RUN dotnet restore api/Folego.Api/Folego.Api.csproj

COPY api/Folego.Api/ api/Folego.Api/
RUN dotnet publish api/Folego.Api/Folego.Api.csproj --configuration Release --no-restore --output /app -p:UseAppHost=false

# Só o runtime do ASP.NET (sem SDK). Já traz ICU e tzdata, que o app usa (pt-BR e horário de Brasília).
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app ./

# Usuário sem privilégio de administrador, que a imagem oficial já cria.
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Folego.Api.dll"]
