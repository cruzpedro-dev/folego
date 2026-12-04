# Publicar o Fôlego no Azure (primeira vez)

Depois disso, cada `git push` na `main` publica sozinho: o CI passa → o workflow **Deploy** monta a imagem,
migra o banco, troca a versão da API e dos lembretes e publica o PWA no GitHub Pages.

O que fica onde:

| Peça | Onde | Custo |
|---|---|---|
| PWA | GitHub Pages | Grátis (repositório privado precisa do GitHub Pro, que vem no Student Developer Pack) |
| API | Azure Container Apps, zero réplicas sem uso | Cota grátis (180.000 vCPU-s por mês) |
| Lembretes | Job do Container Apps a cada 15 min | Cota grátis (~22.000 vCPU-s por mês) |
| Migração | Job manual, chamado pelo deploy | Cota grátis |
| Banco | Azure SQL Basic (5 DTU, 2 GB) | ~US$ 5 por mês, pagos pelo crédito de estudante |
| Logs | Log Analytics com teto de 0,15 GB por dia | Cota grátis (5 GB por mês) |
| Imagem | ghcr.io (GitHub Packages) | Grátis |

## 0. Antes

- Azure para Estudantes ativo e a lista de regiões liberadas (Policy → Assignments → "Allowed resource
  deployment regions"). De preferência `brazilsouth`.
- Azure CLI no PC (`az --version`) e `az login` com o e-mail da PUC.
- Nada de segredo em arquivo: as senhas abaixo vão para variáveis de ambiente do terminal e para os segredos do
  GitHub. Guarde a senha do SQL no seu gerenciador de senhas.

## 1. Primeira imagem

1. No GitHub: **Actions → Deploy → Run workflow**, marcando **"Só publicar a imagem"**. Antes, crie a variável do
   repositório `DEPLOY_HABILITADO` = `true` (Settings → Secrets and variables → Actions → Variables).
2. O pacote `folego-api` aparece em github.com/cruzpedro-dev?tab=packages. Ele nasce **privado**; para o Azure
   conseguir baixar, escolha um:
   - deixar público (só tem o código compilado, sem segredo); ou
   - criar um token clássico só com `read:packages` e usar em `FOLEGO_GHCR_TOKEN` (passo 2).

## 2. Criar a infraestrutura

```powershell
az group create --name rg-folego --location brazilsouth

# Chaves do push de produção (diferentes das do PC):
dotnet run --project api/Folego.Api -- gerar-chaves-push

$env:FOLEGO_SQL_SENHA = "<senha forte, 16+ caracteres>"
$env:FOLEGO_WEBPUSH_PUBLICA = "<chave pública>"
$env:FOLEGO_WEBPUSH_PRIVADA = "<chave privada>"
$env:FOLEGO_GHCR_TOKEN = "<token read:packages, ou vazio se o pacote for público>"

az deployment group create --resource-group rg-folego --template-file infra/main.bicep --parameters infra/main.bicepparam
```

As saídas trazem o endereço da API (`apiUrl`). Depois, criar as tabelas uma vez:

```powershell
az containerapp job start --name folego-migrar --resource-group rg-folego
```

## 3. Deixar o GitHub publicar sozinho (OIDC, sem senha)

O GitHub entra no Azure com um token temporário, confiando numa identidade gerenciada. Nenhuma senha do Azure
fica guardada no GitHub. (Identidade gerenciada em vez de "registro de aplicativo" porque o diretório da PUC
costuma bloquear o registro de aplicativos para alunos.)

```powershell
az identity create --name folego-deploy --resource-group rg-folego
$clientId = az identity show --name folego-deploy --resource-group rg-folego --query clientId --output tsv
$principalId = az identity show --name folego-deploy --resource-group rg-folego --query principalId --output tsv
$grupoId = az group show --name rg-folego --query id --output tsv

# Pode mexer só neste grupo de recursos:
az role assignment create --assignee-object-id $principalId --assignee-principal-type ServicePrincipal --role Contributor --scope $grupoId

# Confia só no ambiente "producao" deste repositório:
az identity federated-credential create --name github-producao --identity-name folego-deploy --resource-group rg-folego `
  --issuer https://token.actions.githubusercontent.com `
  --subject repo:cruzpedro-dev/folego:environment:producao `
  --audiences api://AzureADTokenExchange

$clientId
az account show --query "{tenant: tenantId, assinatura: id}"
```

No GitHub (Settings):

- **Environments → New environment** `producao`.
- **Secrets** do repositório: `AZURE_CLIENT_ID` (o `$clientId`), `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`.
- **Variables**: `AZURE_GRUPO_RECURSOS` = `rg-folego`, `API_URL` = o `apiUrl` do passo 2,
  `DEPLOY_HABILITADO` = `true`.
- **Pages → Source**: GitHub Actions.

Pronto: o próximo push na `main` publica tudo. Para publicar sem push: Actions → Deploy → Run workflow.

## Cuidados

- **Migrações compatíveis com a versão anterior**: o job `migrar` roda antes da API nova subir, então por alguns
  segundos a versão antiga roda com o banco novo. Apagar ou renomear coluna: em duas publicações (primeiro parar
  de usar, depois apagar).
- **Firewall do SQL**: libera só serviços do Azure (`AllowAllWindowsAzureIps`). Para abrir o banco do PC
  (SSMS, Azure Data Studio), adicione o seu IP no portal e tire depois.
- **Trocar as chaves do push** derruba as inscrições: cada aparelho precisa ativar as notificações de novo.
- **Chaves do login** ficam na tabela `DataProtectionKeys` (o contêiner é recriado a cada deploy). Estão sem
  criptografia extra, como os demais dados (o Azure SQL já criptografa o disco com TDE).
