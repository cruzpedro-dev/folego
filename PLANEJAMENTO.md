# Fôlego (app de saúde) — planejamento completo

Criado em 27/11/2026. Projeto principal ("projetão") do Pedro para GitHub, portfólio e LinkedIn.
Pasta pessoal (fora do OneDrive da FDC). **Nada da FDC aqui.**

## Prompt de retomada (colar numa conversa nova)
> Leia o `PLANEJAMENTO.md` desta pasta (app-saude). É o meu projeto principal: um app de
> saúde completo (nutrição, treino, exames, hábitos, treinador com IA, corpo 3D e mapa 3D das academias de
> Betim). Estamos na Fase 0, **no PC pessoal** (`C:\Users\Nunes\Desktop\all\folego`): etapas 1 (programas),
> 2 (estrutura), 3 (login por convite), 5 e 6 (CI) feitas em 30/11/2026. A IA está decidida (seção 6.1: Groq grátis, só nos exames);
> a hospedagem está decidida (seção 6.2: Container Apps + Azure SQL Basic; falta o Pedro ativar o Azure para
> Estudantes); o nome é **Fôlego** (`folego` no código). Próximo passo: conferir a primeira execução do CI depois do
> `git push`; etapa 4 (o Pedro faz `gh auth login` e pede o Student Developer Pack) e etapa 7 (o Pedro ativa o
> Azure para Estudantes e manda as regiões liberadas), que destravam a etapa 8 (deploy).
> Siga o plano, me mostre o que vai fazer antes e atualize este arquivo a cada etapa.

## 1. A ideia em uma frase
Um app de saúde **geral**, que junta o que hoje está espalhado em vários apps (dieta, treino, água,
hábitos, exames), com um **treinador de IA que conhece os seus dados** e um plano que se ajusta sozinho.

## 2. Decisões já tomadas (27/11/2026)
| Tema | Decisão |
|---|---|
| Formato | **App web instalável (PWA)**: abre pelo link, tem ícone na tela do celular, notificações; um código só para celular e computador. Loja (Play Store) só se um dia fizer sentido |
| Quem usa | **Pedro e a namorada** (contas reais, por convite). Para recrutadores: **perfil de demonstração fictício**. Abrir para outras pessoas só se ficar bom e usável |
| Lançamento | **Tudo pronto de uma vez**: desenvolve com o repositório privado e, no lançamento, ele vira público (o histórico de commits continua lá) + site no ar + vídeo + post |
| Hospedagem | Grátis (ver seção 6). Observação: o `github.io` sozinho não serve, porque só hospeda site parado (sem a API em C# e sem banco) |
| Academias no mapa | **Só a localização** (por enquanto, só Betim). Preço e serviços ficam para depois |

## 3. Módulos (tudo entra no lançamento)
1. **Perfil e metas**: peso, altura, idade, sexo, rotina, objetivo (emagrecer, ganhar massa, saúde),
   quantos dias vai à academia, restrições (alergias, vegetariano etc.).
2. **Nutrição**
   - gasto calórico (fórmula de Mifflin-St Jeor) e divisão de proteína, carboidrato e gordura;
   - diário de refeições com a **Tabela TACO** (alimentos brasileiros, da Unicamp);
   - sugestão de cardápio do dia;
   - **refeições favoritas**: monta o "almoço de sempre" uma vez e registra depois com um toque
     (substituiu a foto do prato com IA, decisão do Pedro em 27/11/2026).
3. **Treino**
   - monta a divisão pelos dias de academia (2 a 6 dias: Full Body, AB, ABC…);
   - base aberta de exercícios, com execução e músculos trabalhados;
   - registro de séries e carga, cronômetro de descanso e progressão de carga.
4. **Plano que se ajusta sozinho**: check-in semanal (peso, medidas, treinos feitos) → o sistema vê a
   tendência real e recalcula as calorias e o treino ("você perdeu mais rápido que o previsto: +150 kcal").
5. **Exames de sangue**
   - envia o PDF ou a foto;
   - a IA lê os valores e a faixa de referência do próprio laboratório;
   - você confere lado a lado com o original antes de salvar;
   - histórico em gráfico;
   - ligação com a dieta (ex.: ferritina baixa → alimentos com ferro);
   - lembrete do próximo check-up.
6. **Hábitos**: água (com lembretes), sono, passos (informados à mão no início), sequência de dias.
7. **Calendário com avisos**: treinos, refeições, check-in semanal, exames, lembretes de água.
8. **Dicas e resumo (sem IA)**: dicas do dia por regras, **receitas fit** (o cookie fit) de um banco fixo e
   resumo semanal motivador com os números da semana. Sempre com base nos dados da pessoa.
   **Sem conversa com treinador** (decisão do Pedro, 27/11/2026: o app não tem certificação para orientar).
9. **Economia**:
   - "custo por treino" = mensalidade ÷ treinos no mês;
   - "você economizou R$ X cozinhando em vez de pedir delivery", com os preços informados pela pessoa;
   - gastos com suplementos.
10. **Corpo em 3D**: um boneco que acende os músculos treinados na semana e mostra os esquecidos.
11. **Mapa 3D de Betim**: as academias no mapa (localização), distância de casa, o caminho.
12. **Gamificação**: metas, conquistas, sequência de dias.
13. **Modo casal**: metas em dupla e desafios entre os dois (ex.: quem bebe mais água na semana).

## 4. Regras de segurança (saúde)
- Aviso fixo: **não substitui médico, nutricionista nem educador físico**.
- O app **nunca** dá diagnóstico, receita, remédio ou suplemento. No exame, mostra "fora da faixa de
  referência" e sugere hábitos + "converse com seu médico".
- Valor de exame muito alterado → aviso destacado para procurar atendimento.
- Dieta tem calorias mínimas. Em caso de gravidez, doença informada ou sinais de transtorno alimentar,
  orienta a procurar um profissional em vez de montar o plano.
- Todo valor lido pela IA mostra de onde saiu (trecho do exame), para não "inventar".

## 5. Privacidade (LGPD: saúde e exames são dados sensíveis)
- Contas reais só por convite. A namorada usa **com o consentimento dela**.
- HTTPS, senha com hash, dados de exame criptografados, opção "apagar tudo".
- Arquivo do exame: apagado depois da leitura (fica só o valor conferido). A decidir na Fase 5.
- **Nenhum dado real no GitHub**: o repositório público só tem código e o perfil fictício.
  As chaves ficam em variáveis secretas, nunca no código.

## 6. Arquitetura e tecnologias
```
Celular / computador (PWA)  ──►  API em C# (.NET)  ──►  Banco SQL
   React + TypeScript            ASP.NET Core           (SQL Server / Azure SQL)
   Three.js (corpo e mapa 3D)    rotinas em segundo plano (lembretes, check-in)
   notificações (Web Push)       IA (exames, foto do prato, treinador)
```
| Parte | Tecnologia | Onde fica (grátis) |
|---|---|---|
| Telas (PWA) | React + TypeScript + Vite; Three.js (react-three-fiber) para o 3D | GitHub Pages |
| API | ASP.NET Core (.NET 10), Entity Framework, login com ASP.NET Identity | Azure Container Apps (cota grátis mensal) |
| Banco | SQL Server (Azure SQL Basic, 5 DTU) | Azure, ~US$ 5/mês pago pelo crédito de estudante |
| Rotinas | Lembretes, check-in semanal, avisos do calendário | Container Apps Job com horário (cron), cota grátis |
| IA | Só na leitura do exame, pela **camada grátis do Groq** | Grátis (decisão de 27/11/2026, seção 6.1) |
| Qualidade | Testes (xUnit, Playwright), Docker para rodar local, CI/CD no GitHub Actions | GitHub |

Plano B, se o Azure para Estudantes não der ou acabar: banco no Neon (PostgreSQL grátis); a API continua no Container Apps.

### 6.1 IA: como é cobrada e opções grátis (estudo de 27/11/2026)
**Como funciona a cobrança.** Paga-se por **token** (pedaço de texto, ~¾ de palavra), em US$ por milhão
de tokens (MTok), com preço separado para o que **entra** (pergunta + dados + imagem) e o que **sai** (resposta).
Imagem também vira tokens de entrada (~1.500 por foto). Descontos: **cache** (parte repetida do pedido sai por
5–10% do preço) e **lote** (pedido sem pressa, ex.: resumo semanal, sai 50% mais barato). É pré-pago, com
**limite de gasto** configurável no painel.

**Preços oficiais (claude.com, 27/11/2026)**: Claude Haiku 5.5 = US$ 0,10 entrada / 0,50 saída por MTok;
Claude Sonnet 5.5 = US$ 2 / 10. Contas novas ganham crédito grátis para testar (valor não divulgado).

**Uso estimado por mês (2 pessoas)**: 2 exames, 180 fotos de prato, 60 dicas, 8 resumos semanais, 300
mensagens de conversa. Conta feita em script (hipótese de uso, conferir com o uso real na Fase 9):
| Modelo | Custo/mês |
|---|---|
| Tudo no Haiku 5.5 | ~US$ 0,40 |
| **Misto: Sonnet 5.5 nos exames, Haiku 5.5 no resto** | **~US$ 0,46** (com folga ×2 para o "raciocínio" do modelo: ~US$ 1) |
| Tudo no Sonnet 5.5 | ~US$ 7,90 |

**Comparação das opções**
| Opção | Custo | Problema |
|---|---|---|
| **API do Claude (misto)** | ~US$ 1/mês | Precisa de cartão para colocar crédito. Não usa os dados para treinar a IA |
| Gemini, camada grátis | R$ 0 | **O Google usa o conteúdo grátis para melhorar os produtos** → não serve para exame e dados da namorada (LGPD). Só serviria no perfil demo |
| Groq, camada grátis | R$ 0 | Modelos abertos, limite diário, modelos mudam/saem com frequência; leitura de exame (imagem) fraca/incerta |
| GitHub Models | R$ 0 | Feito para protótipo, limite baixo por dia; fontes divergem se continua ativo |
| Azure para Estudantes (US$ 100) | R$ 0 | **O crédito não paga produtos do Marketplace** (é por onde o Claude é vendido no Azure). Azure OpenAI tem relatos de bloqueio em conta de estudante, e o crédito já vai para a API e o banco |
| Modelo aberto no próprio servidor | > US$ 1/mês | Precisa de máquina com GPU; servidor grátis não aguenta. Só no PC ligado |
| Menos IA | — | Já é o plano: calorias, macros, treino e plano adaptativo são **cálculo normal, sem IA** |

### 6.2 Hospedagem: estudo de 27/11/2026 (documentação oficial da Microsoft, Neon e Render)
**Azure para Estudantes**: US$ 100 de crédito por 12 meses, sem cartão, com e-mail da faculdade (aluno em tempo
integral). Renova todo ano enquanto for estudante. Se o crédito acabar ou não renovar, os recursos são
desligados (90 dias para migrar). Uso permitido: estudo e demonstração de software (portfólio serve).
Cuidados: só deixa criar recursos em **~5 regiões** (ver em Policy → Assignments → "Allowed resource
deployment regions"); o crédito **não paga Marketplace**.

| Peça | Opção | Grátis? | Observação |
|---|---|---|---|
| Telas (PWA) | GitHub Pages | Sim | Continua como planejado |
| API em C# | **Azure Container Apps** (consumo) | Sim: 180.000 vCPU-s + 2 milhões de pedidos/mês, desliga sozinho sem uso | Primeiro acesso depois de parado demora alguns segundos. Lembretes por "job" com horário (cron). Imagem no GitHub (ghcr.io, grátis), não no Azure Container Registry (pago) |
| API em C# | App Service F1 | Sim | Dorme sem uso e não tem "Always On" → lembretes não rodam. Não serve |
| Banco | Azure SQL camada grátis | Sim | 100.000 vCore-s/mês ≈ **55 h ligado** (0,5 vCore); pausa só após 15 min parado (fixo). Uso diário + lembretes pode **esgotar no meio do mês** e o banco para até o mês seguinte. Arriscado |
| Banco | **Azure SQL Basic (5 DTU, 2 GB)** | Pago pelo crédito: ~US$ 5/mês (≈ US$ 60/ano dos 100) | Sempre ligado, sem surpresa. Preço por resposta da Microsoft em maio/2026: conferir na calculadora |
| Banco | Neon (PostgreSQL) grátis | Sim, sem prazo | 100 h de computação/mês, desliga após 5 min parado, 1 GB. Troca SQL Server por PostgreSQL |
| Tudo fora do Azure | Render grátis + Neon | Sim | Render dorme após 15 min e leva ~1 min para acordar; sem cron no grátis. Pior experiência |

**Recomendação do Claude**: Container Apps (API, grátis) + Azure SQL Basic (pago pelo crédito) + GitHub Pages.
Mantém o currículo coerente (C# + SQL Server + Azure), sem risco de o banco parar no meio do mês.
Quando sair da faculdade: ~US$ 5/mês, ou migrar o banco para o Neon (o Entity Framework facilita).

**Decisão do Pedro (27/11/2026): Azure + SQL Basic**, como recomendado. Azure para Estudantes **ainda não ativado**:
ativar antes da Fase 0 (passo a passo abaixo).

**Ativar o Azure para Estudantes (o Pedro faz)**
1. Abrir https://azure.microsoft.com/free/students e clicar em **Start free** (Começar gratuitamente).
2. Entrar com o **e-mail da PUC**. Se pedir, confirmar o e-mail de estudante e aceitar os termos (sem cartão).
3. No portal (portal.azure.com), buscar **Policy** → **Assignments** → "Allowed resource deployment regions" →
   anotar as regiões liberadas e mandar para o Claude (de preferência Brazil South, se estiver na lista).
4. Conferir o crédito em https://www.microsoftazuresponsorships.com.

**Onde a IA é realmente necessária** (pergunta do Pedro, 27/11/2026)
| Parte | Precisa de IA? | Sem IA ficaria assim |
|---|---|---|
| Ler o exame (PDF/foto) | **Sim** | Digitar os valores à mão (os laudos mudam muito de um laboratório para outro) |
| Foto do prato | **Sim** | Buscar o alimento na TACO e digitar a quantidade |
| Conversa com o treinador | **Sim** | Não existe sem IA |
| Dicas do dia | Não | Banco de dicas + regras ("bebeu pouca água ontem" → dica de água) |
| Resumo semanal | Não | Texto-modelo com os números da semana; a IA só deixaria o texto mais natural |
| Receitas fit | Não | Banco fixo de receitas (filtradas por meta e restrição) |
| Exame → dieta | Não, e é melhor sem | Tabela fixa (ex.: ferritina baixa → alimentos com ferro da TACO): mais segura, a IA não "inventa" |
| Calorias, macros, treino, plano adaptativo, calendário, economia, 3D, gamificação | Não | Cálculo normal |

Só 3 partes precisam de IA. O custo quase não muda (~US$ 0,35/mês no Haiku), porque quem pesa é a
conversa; a vantagem é o app **funcionar inteiro mesmo sem crédito** (só essas 3 partes param).

**Perfil demo: respostas prontas** (decidido pelo Pedro em 27/11/2026): a IA da demo mostra respostas
gravadas antes, sem custo e sem risco de alguém gastar o crédito.

**Decisões do Pedro (27/11/2026)**
- **Só serviço grátis: Groq.** Pelos termos do Groq, os dados não treinam a IA e os registros ficam até 30 dias
  (dá para ligar "retenção zero" nas configurações: fazer isso na Fase 8).
- **Sem conversa com treinador** (falta de certificação). Dicas, receitas e resumo semanal **sem IA**.
- **Exames bem no final** do projeto (virou a Fase 8).
- Se o Groq não ler bem os exames na Fase 8, o plano B é digitar os valores à mão (o app continua funcionando).
- Recomendação anterior do Claude, para referência: Claude misto, ~US$ 1/mês.

## 7. Fontes de dados
| Dado | Fonte | Conferir |
|---|---|---|
| Alimentos | Tabela TACO (NEPA/Unicamp) | Licença de uso e formato do arquivo |
| Exercícios | Base aberta (ex.: wger) | Licença (atribuição) e se tem nomes em português |
| Mapa e prédios de Betim | OpenStreetMap | Atribuição (ODbL) |
| Academias de Betim | OpenStreetMap (`leisure=fitness_centre`) + complemento manual só com a localização | Quantas existem no OSM |

## 8. Ordem de construção (repositório privado até o lançamento)
| Fase | Entrega | Estimativa |
|---|---|---|
| 0 · Fundação | Repositório privado, estrutura (API + PWA), login, banco, CI/CD, deploy de teste | 1 semana |
| 1 · Perfil e cálculos | Perfil, metas, gasto calórico e macros, com testes | 1 semana |
| 2 · Treino | Base de exercícios, montagem da divisão, registro de séries, progressão | 2 semanas |
| 3 · Nutrição e hábitos | TACO, diário, refeições favoritas, cardápio, água, sono, notificações | 2 semanas |
| 4 · Calendário, plano adaptativo e economia | Avisos, check-in semanal, recálculo, economia do mês | 2 semanas |
| 5 · Dicas e resumo | Dicas do dia por regras, receitas fit, resumo semanal (sem IA) | 1 semana |
| 6 · 3D | Corpo 3D (músculos) + mapa 3D de Betim com as academias | 2 semanas |
| 7 · Gamificação e modo casal | Metas, conquistas, desafios em dupla | 1 semana |
| 8 · Exames (bem no final, pedido do Pedro em 27/11/2026) | Upload, leitura com IA grátis (Groq), conferência, histórico, ligação com a dieta por tabela fixa | 2 semanas |
| 9 · Teste de verdade | Pedro e a namorada usando por 2–4 semanas; corrigir, polir, revisão de segurança | 2–4 semanas |
| 10 · Lançamento | Repositório público (sem dados reais), README com GIFs, perfil demo, vídeo, post, cartão no portfólio | 1 semana |

Total estimado: **~4 a 5 meses**, no ritmo de estágio + faculdade. Com IA ajudando, pode ser menos.

### Fase 0 · plano detalhado (27/11/2026, aguardando o ok do Pedro)
**Repositório**: GitHub **privado** `cruzpedro-dev/folego` (enviado em 30/11/2026). No PC pessoal:
`git clone https://github.com/cruzpedro-dev/folego.git`. Commits só no nome do Pedro (sem o Claude).
Skill e agente de sites 3D: repositório público `cruzpedro-dev/sites-imersivos-3d` (README com a instalação).

**Onde desenvolver: no PC pessoal** (decisão de 27/11/2026). No PC da FDC a instalação do .NET pediu
administrador, então o projeto vai para o PC pessoal (só este arquivo existe até agora).
Docker não é necessário: a imagem do app é montada no GitHub Actions (na nuvem).

**Instalar no PC pessoal** (PowerShell; aceitar a janela de administrador quando aparecer):
```powershell
winget install --id Microsoft.DotNet.SDK.10 -e
winget install --id GitHub.cli -e
winget install --id Microsoft.AzureCLI -e
winget install --id Git.Git -e
winget install --id OpenJS.NodeJS.LTS -e
```
SQL Server Express LocalDB: o Claude passa o passo a passo na hora (não está no winget).

**Instalado no PC pessoal (30/11/2026)**, na pasta `C:\Users\Nunes\Desktop\all\folego` (clone do repositório):
| Programa | Versão |
|---|---|
| .NET SDK | 10.0.400 (já tinha) |
| Git | já tinha |
| Node.js | v24.19.0 (já tinha) |
| GitHub CLI (`gh`) | 2.106.0 |
| Azure CLI (`az`) | 2.93.0 |
| SQL Server LocalDB | 2025 (17.0.1000.7), instância `MSSQLLocalDB`. Baixado pelo instalador do SQL Server 2025 Express (`/ACTION=Download /MEDIATYPE=LocalDB`) e instalado pelo `SqlLocalDB.msi` |
| Entity Framework CLI (`dotnet-ef`) | 10.0.15 (ferramenta global, mesma versão do .NET 10) |
Atenção: GitHub Pages em repositório **privado** exige GitHub Pro, que é grátis no GitHub Student Developer Pack.

| # | O Claude faz | O Pedro faz |
|---|---|---|
| 1 ✅ | Instalou tudo em 30/11/2026 (ver lista acima) | Aceitou a licença do LocalDB |
| 2 ✅ | Criou a estrutura em 30/11/2026 (detalhes abaixo da tabela) | — |
| 3 ✅ | Login por convite feito em 30/11/2026 (detalhes abaixo da tabela) | Testar o login no navegador |
| 4 | — | Entrar no GitHub pelo `gh auth login`; pedir o Student Developer Pack (para o GitHub Pro) |
| 5 ✅ | O repositório privado `folego` já existia (criado no PC da FDC); o código vai por `git push` | — |
| 6 ✅ | CI escrito em 30/11/2026 (`.github/workflows/ci.yml`, detalhes abaixo). Conferir a primeira execução depois do push | Fazer o `git push` |
| 7 | — | Ativar o Azure para Estudantes e mandar as regiões liberadas |
| 8 | Criar o Azure SQL Basic e o Container Apps pelo `az`; deploy automático da API (imagem no ghcr.io) e do PWA (GitHub Pages) | Aprovar os comandos e conectar o `az login` |
| 9 | Teste do deploy: abrir o link, criar a conta de teste e entrar | Abrir no celular e instalar o ícone |

**Etapa 2 · o que foi criado (30/11/2026)**
- `Folego.slnx` + `global.json` (SDK .NET 10, `latestFeature`).
- `api/Folego.Api`: ASP.NET Core minimal API. EF Core SqlServer 10.0.15, `FolegoDbContext` ainda vazio (tabelas na etapa 3).
  Endpoints: `/api/status`, `/health` (API de pé), `/health/ready` (fala com o banco; dá 503 até a primeira migração
  criar o banco `Folego`), `/openapi/v1.json` (só no PC). CORS lido de `Cors:Origens` (no PC: `http://localhost:5173`).
  Banco do PC: `(localdb)\MSSQLLocalDB`, banco `Folego`, em `appsettings.Development.json`.
- `tests/Folego.Api.Tests`: xUnit + `WebApplicationFactory` (2 testes: `/health` e `/api/status`), sem banco.
- `web/`: Vite 8 + React 19 + TypeScript, PWA com `vite-plugin-pwa` (manifesto, service worker, ícones gerados do
  `public/logo.svg` com `npm run icones`). Tela inicial mostra se a API está conectada. `VITE_API_URL` = endereço da
  API; `VITE_BASE` = caminho no GitHub Pages (`/folego/`), usado no deploy.
  `npm audit` aponta 4 avisos moderados no `workbox-build` (só no build do service worker, não vai para o app);
  o "conserto" sugerido rebaixaria o plugin. Rever na Fase 10.
- `README.md`, `.gitignore` (.NET + Node + segredos), `.gitattributes`, `web/.env.example`, `.claude/launch.json`.
- Conferido: `dotnet test` (2 de 2), `npm run build`, `npm run lint`, e a tela no navegador falando com a API.

**Etapa 3 · login por convite (30/11/2026)**
- **Contas**: ASP.NET Identity (`Usuario` = `IdentityUser` + `Nome` + `CriadoEm`), login pelo e-mail.
  Token **Bearer** (accessToken de 1 h + refreshToken de 14 dias), sem cookie: o PWA (GitHub Pages) e a API (Azure)
  ficam em domínios diferentes e o navegador bloqueia cookie entre sites. O PWA guarda os tokens no `localStorage`
  e renova sozinho quando o token vence.
- **Senha**: mínimo de 10 caracteres, sem regra de símbolo/maiúscula (recomendação do NIST). Bloqueio de 15 min
  depois de 5 tentativas erradas. Mensagens de erro do Identity em português (`ErrosIdentityEmPortugues`).
- **Convites** (tabela `Convites`): código `XXXX-XXXX-XXXX` (sem 0/O/1/I/L), uso único, vale 7 dias (padrão),
  pode ser preso a um e-mail. No banco fica **só o hash SHA-256** do código. O cadastro reserva o convite com um
  UPDATE único dentro de uma transação: se o cadastro falha (senha fraca, e-mail repetido), o convite continua valendo;
  dois cadastros ao mesmo tempo não usam o mesmo convite.
  Criar convite (não há tela de admin ainda): `dotnet run --project api/Folego.Api -- criar-convite [email] [dias]`.
  Link de convite: `<endereço do app>/?convite=CODIGO` abre o cadastro com o código preenchido.
- **Endpoints**: `POST /api/auth/registrar`, `POST /api/auth/entrar`, `POST /api/auth/renovar`, `GET /api/auth/eu`.
- **Banco**: migração `Inicial` (tabelas do Identity + `Convites`). No PC, a API aplica as migrações sozinha ao
  iniciar (só em Development). Em produção, a migração entra no deploy (etapa 8).
- **Testes**: 23 passando. Cada classe de teste cria um banco `Folego_Testes_<guid>` no LocalDB e apaga no fim.
  No GitHub Actions (etapa 6), apontar a variável `FOLEGO_TESTES_SQL` para um SQL Server em contêiner.
- **PWA**: telas de entrar e de cadastro (com convite), tela inicial com "Olá, <nome>" e "Sair".
- Conferido no navegador: senha curta recusada com mensagem, cadastro pelo link de convite, recarregar mantém a
  sessão, sair, senha errada recusada, entrar de novo. Conta de teste apagada do banco local depois.
- Falta o Pedro: testar o login no navegador com um convite gerado pelo comando acima.

**Etapa 6 · CI no GitHub Actions (30/11/2026)**: `.github/workflows/ci.yml`, roda a cada push na `main`, em pull request
e à mão (`workflow_dispatch`). Dois jobs em paralelo:
- **API**: .NET pela versão do `global.json`, build em Release com aviso virando erro (`-warnaserror`) e os testes
  contra um **SQL Server 2022 em contêiner** (`mcr.microsoft.com/mssql/server`, edição Developer, licença aceita
  por `ACCEPT_EULA=Y`; senha descartável gerada por execução). Os testes recebem o servidor pela `FOLEGO_TESTES_SQL`.
- **PWA**: Node 24, `npm ci`, lint e build.
Os mesmos comandos passaram no PC (build Release sem avisos, 23 de 23 testes). Minutos do Actions: repositório
privado tem cota grátis mensal (2.000 min no plano Free, 3.000 no Pro).

## 9. Lançamento (checklist)
- [ ] Varredura de segredos e dados reais no histórico antes de tornar o repositório público
- [ ] Perfil demo fictício carregado e com botão "Entrar como demonstração"
- [ ] README PT/EN: o que é, GIFs, arquitetura, como rodar, avisos de saúde
- [ ] Vídeo de 30–60 s mostrando o app no celular
- [ ] Post no LinkedIn + cartão no portfólio (área `backend` + `ia` + `web`)

## 10. Decisões pendentes
- **Nome do app: Fôlego** (escolhido pelo Pedro em 27/11/2026). Nos nomes técnicos (repositório, link, pastas
  do código) fica **`folego`**, sem acento. Falta o Pedro conferir o domínio (registro.br) e a marca (INPI).
  Estudo de 27/11/2026 (busca na web e na App Store; INPI e domínio **não** conferidos):
  | Nome | Já existe? |
  |---|---|
  | Vigor | **Sim**: app "Vigor" da Novo Nordisk no Brasil + app de calorias "Vigor" → evitar |
  | Rotina | **Sim**: app "Rotina" de saúde na App Store + dezenas de "Rotina de hábitos" → evitar |
  | Pulso | Muitos apps de batimento cardíaco com "Pulso" no nome → confunde |
  | Tônus | "Tonus Gym" na App Store → evitar |
  | **Fôlego** | Nenhum app encontrado (lembra respiração/asma, mas também "ganhar fôlego") |
  | **Prumo** | Nenhum app encontrado (prumo = equilíbrio, "estar no prumo") |
  | **Brio** | Só nomes parecidos (AltaBrio, StreamBrio, CF Brio de academia no Canadá) |
  | **Elã** | Nenhum app encontrado (elã = entusiasmo, energia; o til pode atrapalhar em link e busca) |
  Antes de fechar: o Pedro confere o domínio em registro.br e o nome no INPI (busca de marca, classe 9 e 44).
- **IA**: decidida em 27/11/2026 (seção 6.1): Groq grátis, só nos exames. Foto do prato trocada por refeições favoritas.
- **Hospedagem**: decidida em 27/11/2026 (seção 6.2): Container Apps + Azure SQL Basic + GitHub Pages.
  **Falta o Pedro ativar o Azure para Estudantes** e mandar as regiões liberadas.
- **Outras ideias do Pedro** para encaixar (ele disse em 27/11/2026 que tem mais).
- Depois: preço e serviços das academias, abrir para outras pessoas, Play Store.
