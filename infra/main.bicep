// Infraestrutura do Fôlego no Azure (seção 6.2 do PLANEJAMENTO.md):
// Azure SQL Basic + Container Apps (API que desliga sem uso) + jobs "migrar" e "processar-lembretes".
// O PWA fica no GitHub Pages, fora daqui. Como rodar: infra/README.md.

targetScope = 'resourceGroup'

@description('Região. Precisa estar entre as liberadas pelo Azure para Estudantes (Policy → Assignments).')
param location string = resourceGroup().location

@description('Prefixo dos nomes dos recursos.')
@minLength(3)
@maxLength(12)
param prefixo string = 'folego'

@description('Imagem da API. O workflow de deploy troca pela versão nova a cada publicação.')
param imagem string

@description('Usuário do GitHub para baixar a imagem do ghcr.io (vazio se o pacote for público).')
param registroUsuario string = ''

@description('Token do GitHub só com read:packages (vazio se o pacote for público).')
@secure()
param registroSenha string = ''

@description('Login de administrador do SQL.')
param sqlAdminUsuario string = 'folegoadmin'

@description('Senha de administrador do SQL (forte; guardar no gerenciador de senhas).')
@secure()
@minLength(16)
param sqlAdminSenha string

@description('Chave pública VAPID (comando gerar-chaves-push).')
param webPushChavePublica string

@description('Chave privada VAPID (comando gerar-chaves-push).')
@secure()
param webPushChavePrivada string

@description('Endereço do PWA (GitHub Pages), liberado no CORS.')
param origemWeb string = 'https://cruzpedro-dev.github.io'

@description('Liga o botão "Entrar como demonstração".')
param demoHabilitado bool = true

@description('De quanto em quanto tempo conferir os lembretes (cron em UTC).')
param cronLembretes string = '*/15 * * * *'

var sufixo = uniqueString(resourceGroup().id)
var nomeSql = '${prefixo}-sql-${sufixo}'
var temRegistro = !empty(registroSenha)

var segredosComuns = concat([
  { name: 'conexao-sql', value: conexaoSql }
  { name: 'webpush-privada', value: webPushChavePrivada }
], temRegistro ? [{ name: 'registro-senha', value: registroSenha }] : [])

var registros = temRegistro ? [{ server: 'ghcr.io', username: registroUsuario, passwordSecretRef: 'registro-senha' }] : []

var conexaoSql = 'Server=tcp:${sql.properties.fullyQualifiedDomainName},1433;Initial Catalog=folego;User ID=${sqlAdminUsuario};Password=${sqlAdminSenha};Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;'

var ambienteComum = [
  { name: 'ConnectionStrings__Folego', secretRef: 'conexao-sql' }
  { name: 'WebPush__ChavePublica', value: webPushChavePublica }
  { name: 'WebPush__ChavePrivada', secretRef: 'webpush-privada' }
]

// Pouco recurso: 0,25 vCPU e 0,5 GB cabem com folga na cota grátis do Container Apps.
var recursos = { cpu: json('0.25'), memory: '0.5Gi' }

// --- Banco: Azure SQL Basic (5 DTU, 2 GB), ~US$ 5/mês pagos pelo crédito ---------------------------------

resource sql 'Microsoft.Sql/servers@2023-08-01' = {
  name: nomeSql
  location: location
  properties: {
    administratorLogin: sqlAdminUsuario
    administratorLoginPassword: sqlAdminSenha
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

// Libera só serviços do Azure (o Container Apps). Rede privada (VNet) custaria mais.
resource sqlFirewallAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: sql
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource banco 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: sql
  name: 'folego'
  location: location
  sku: {
    name: 'Basic'
    tier: 'Basic'
    capacity: 5
  }
  properties: {
    maxSizeBytes: 2147483648
    // Backup só na região (mais barato que o geo-redundante, que é o padrão).
    requestedBackupStorageRedundancy: 'Local'
  }
}

// --- Logs: Log Analytics com teto diário para não sair da cota grátis (5 GB/mês) ----------------------

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${prefixo}-logs'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: json('0.15') }
  }
}

// --- Container Apps (só consumo: paga por uso, com cota grátis mensal) -------------------------------

resource ambiente 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${prefixo}-ambiente'
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
  }
}

resource api 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${prefixo}-api'
  location: location
  properties: {
    managedEnvironmentId: ambiente.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
      }
      secrets: segredosComuns
      registries: registros
    }
    template: {
      containers: [
        {
          name: 'api'
          image: imagem
          resources: recursos
          env: concat(ambienteComum, [
            { name: 'Cors__Origens__0', value: origemWeb }
            { name: 'Demo__Habilitado', value: string(demoHabilitado) }
          ])
          probes: [
            {
              type: 'Startup'
              httpGet: { path: '/health', port: 8080 }
              periodSeconds: 3
              failureThreshold: 20
            }
            {
              type: 'Liveness'
              httpGet: { path: '/health', port: 8080 }
              periodSeconds: 30
            }
            {
              type: 'Readiness'
              httpGet: { path: '/health/ready', port: 8080 }
              periodSeconds: 15
            }
          ]
        }
      ]
      // Zero réplicas sem uso (grátis parado); o primeiro acesso depois demora alguns segundos.
      scale: {
        minReplicas: 0
        maxReplicas: 1
        rules: [
          {
            name: 'http'
            http: { metadata: { concurrentRequests: '50' } }
          }
        ]
      }
    }
  }
}

// Job manual: o workflow de deploy roda antes de trocar a versão da API.
resource jobMigrar 'Microsoft.App/jobs@2024-03-01' = {
  name: '${prefixo}-migrar'
  location: location
  properties: {
    environmentId: ambiente.id
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 600
      replicaRetryLimit: 0
      manualTriggerConfig: {
        parallelism: 1
        replicaCompletionCount: 1
      }
      secrets: segredosComuns
      registries: registros
    }
    template: {
      containers: [
        {
          name: 'migrar'
          image: imagem
          args: ['migrar']
          resources: recursos
          env: ambienteComum
        }
      ]
    }
  }
}

// Job com horário: confere e manda os lembretes (a API desliga sem uso, então não dá para ser um timer nela).
resource jobLembretes 'Microsoft.App/jobs@2024-03-01' = {
  name: '${prefixo}-lembretes'
  location: location
  properties: {
    environmentId: ambiente.id
    configuration: {
      triggerType: 'Schedule'
      replicaTimeout: 300
      replicaRetryLimit: 0
      scheduleTriggerConfig: {
        cronExpression: cronLembretes
        parallelism: 1
        replicaCompletionCount: 1
      }
      secrets: segredosComuns
      registries: registros
    }
    template: {
      containers: [
        {
          name: 'lembretes'
          image: imagem
          args: ['processar-lembretes']
          resources: recursos
          env: ambienteComum
        }
      ]
    }
  }
}

output apiUrl string = 'https://${api.properties.configuration.ingress.fqdn}'
output nomeApi string = api.name
output nomeJobMigrar string = jobMigrar.name
output nomeJobLembretes string = jobLembretes.name
output servidorSql string = sql.properties.fullyQualifiedDomainName
