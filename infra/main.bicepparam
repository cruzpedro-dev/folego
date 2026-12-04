// Parâmetros do main.bicep. Os segredos vêm de variáveis de ambiente (nunca ficam neste arquivo).
using './main.bicep'

param prefixo = 'folego'
param imagem = 'ghcr.io/cruzpedro-dev/folego-api:latest'
param registroUsuario = 'cruzpedro-dev'
param registroSenha = readEnvironmentVariable('FOLEGO_GHCR_TOKEN', '')
param sqlAdminSenha = readEnvironmentVariable('FOLEGO_SQL_SENHA')
param webPushChavePublica = readEnvironmentVariable('FOLEGO_WEBPUSH_PUBLICA')
param webPushChavePrivada = readEnvironmentVariable('FOLEGO_WEBPUSH_PRIVADA')
param origemWeb = 'https://cruzpedro-dev.github.io'
param demoHabilitado = true
param cronLembretes = '*/15 * * * *'
