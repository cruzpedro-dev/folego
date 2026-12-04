# Fôlego (app de saúde) — planejamento completo

Criado em 27/11/2026. Projeto principal ("projetão") do Pedro para GitHub, portfólio e LinkedIn.
Pasta pessoal (fora do OneDrive da FDC). **Nada da FDC aqui.**

## Prompt de retomada (colar numa conversa nova)
> Leia o `PLANEJAMENTO.md` desta pasta (app-saude). É o meu projeto principal: um app de
> saúde completo (nutrição, treino, exames, hábitos, corpo 3D e mapa 3D das academias de
> Betim). Estamos na Fase 0, **no PC pessoal** (`C:\Users\Nunes\Desktop\all\folego`): etapas 1 (programas),
> 2 (estrutura), 3 (login por convite), 5 e 6 (CI) feitas em 30/11/2026. As **Fases 1** (perfil e cálculos) e
> **2** (treino), **3** (hábitos, TACO, diário, favoritas, cardápio), **4** (check-in, plano adaptativo, calendário,
> economia) e **5** (dicas, receitas, resumo semanal) também foram feitas em 30/11/2026, adiantadas (ver as seções
> delas). Em 01/12/2026, só no motor (sem telas): dados do corpo 3D, **Fase 7** (gamificação e modo casal), LGPD,
> **Fase 8 sem IA** (exames digitados), o perfil de demonstração e as **notificações Web Push** (testadas no Chrome).
> Em 04/12/2026, a **preparação do deploy** (Dockerfile, Bicep, workflow; falta só o Azure). Faltam: publicar
> (passo a passo em `infra/README.md`) e todo o visual.
> Nada disso tem commit ainda. **Sem IA no app** (decisão de 04/12/2026: os exames são digitados à mão);
> a hospedagem está decidida (seção 6.2: Container Apps + Azure SQL Basic; falta o Pedro ativar o Azure para
> Estudantes); o nome é **Fôlego** (`folego` no código). Próximo passo: conferir a primeira execução do CI depois do
> `git push`; etapa 4 (o Pedro faz `gh auth login` e pede o Student Developer Pack) e etapa 7 (o Pedro ativa o
> Azure para Estudantes e manda as regiões liberadas), que destravam a etapa 8 (deploy) e as notificações. **Decisão do Pedro (30/11/2026): o mapa 3D de Betim
> foi abandonado, e o visual atual é provisório** (primeiro o "motor" todo funcionando, depois o redesenho). O corpo
> 3D fica para a fase do visual; antes disso, só os dados (músculos treinados e esquecidos na semana).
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
   - você digita os valores e a faixa de referência do próprio laboratório (sem IA, decisão de 04/12/2026);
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

## 5. Privacidade (LGPD: saúde e exames são dados sensíveis)
- Contas reais só por convite. A namorada usa **com o consentimento dela**.
- HTTPS, senha com hash, dados de exame criptografados, opção "apagar tudo".
- Arquivo do exame: o app não recebe PDF nem foto, só os valores digitados.
- **Nenhum dado real no GitHub**: o repositório público só tem código e o perfil fictício.
  As chaves ficam em variáveis secretas, nunca no código.

## 6. Arquitetura e tecnologias
```
Celular / computador (PWA)  ──►  API em C# (.NET)  ──►  Banco SQL
   React + TypeScript            ASP.NET Core           (SQL Server / Azure SQL)
   Three.js (corpo e mapa 3D)    rotinas em segundo plano (lembretes, check-in)
   notificações (Web Push)
```
| Parte | Tecnologia | Onde fica (grátis) |
|---|---|---|
| Telas (PWA) | React + TypeScript + Vite; Three.js (react-three-fiber) para o 3D | GitHub Pages |
| API | ASP.NET Core (.NET 10), Entity Framework, login com ASP.NET Identity | Azure Container Apps (cota grátis mensal) |
| Banco | SQL Server (Azure SQL Basic, 5 DTU) | Azure, ~US$ 5/mês pago pelo crédito de estudante |
| Rotinas | Lembretes, check-in semanal, avisos do calendário | Container Apps Job com horário (cron), cota grátis |
| IA | Nenhuma: exames digitados à mão (decisão de 04/12/2026; o estudo está na seção 6.1) | — |
| Qualidade | Testes (xUnit, Playwright), Docker para rodar local, CI/CD no GitHub Actions | GitHub |

Plano B, se o Azure para Estudantes não der ou acabar: banco no Neon (PostgreSQL grátis); a API continua no Container Apps.

### 6.1 IA: como é cobrada e opções grátis (estudo de 27/11/2026)
> **Decisão final (04/12/2026): o app não usa IA.** O Pedro tirou também a leitura de exame com o Groq; os
> exames ficam digitados à mão. O estudo abaixo fica só como registro.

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
- **04/12/2026: sem IA nenhuma.** O Pedro desistiu da leitura com o Groq: o plano B (digitar à mão) virou o plano.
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
| 8 · Exames (bem no final, pedido do Pedro em 27/11/2026) | Exames digitados com a faixa do laboratório, histórico, ligação com a dieta por tabela fixa (sem IA) | 2 semanas |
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
| 8 | **Preparada em 04/12/2026** (ver "Preparação do deploy"). Criar o Azure SQL Basic e o Container Apps pelo `az`; deploy automático da API (imagem no ghcr.io) e do PWA (GitHub Pages) | Aprovar os comandos e conectar o `az login` |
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

### Fase 1 · perfil e cálculos (feita em 30/11/2026, sem commit ainda)
Começada antes de fechar a Fase 0 porque o que falta lá (etapas 4, 7, 8 e 9) depende do Pedro (GitHub e Azure).
- **Perfil** (tabela `Perfis`, um por usuário, apagado junto com a conta): data de nascimento, sexo (só para a
  fórmula), altura, peso, peso meta (opcional; entra no plano adaptativo da Fase 4), nível de atividade, objetivo,
  dias de academia, restrições (vegetariano, vegano, sem lactose, sem glúten, alergias) e 3 perguntas de saúde
  (grávida/amamentando, condição que pede dieta orientada, transtorno alimentar). Migração `Perfil`.
- **Cálculo** (`CalculadoraPlano`, sem IA, testado à parte):
  | Item | Regra |
  |---|---|
  | Gasto em repouso (TMB) | Mifflin-St Jeor: 10·peso + 6,25·altura − 5·idade + 5 (homem) ou − 161 (mulher) |
  | Gasto do dia | TMB × fator de atividade (1,2 / 1,375 / 1,55 / 1,725 / 1,9) |
  | Meta | Emagrecer: −20%, no máximo −500 kcal. Ganhar massa: +10%, no máximo +300 kcal. Manter/saúde: o gasto |
  | Mínimo seguro | Nunca abaixo da TMB nem de 1.200 kcal (mulher) / 1.500 kcal (homem); se ajustar, avisa |
  | Proteína | g/kg: emagrecer 2,0; ganhar massa 1,8; manter 1,6; saúde 1,2 |
  | Gordura | 25% das calorias (mínimo 0,6 g/kg) |
  | Carboidrato | o que sobra |
  | Água | 35 ml/kg |
  | Com IMC ≥ 30 | proteína, gordura mínima e água pelo peso que daria IMC 25 |
  Kcal arredondadas de 10 em 10. Acima de 65 anos: aviso para confirmar com profissional.
- **Sem plano** (mostra a orientação de procurar profissional, só o IMC aparece): menor de 18 anos, grávida ou
  amamentando, condição de saúde que pede dieta orientada, transtorno alimentar, ou IMC < 18,5 querendo emagrecer.
- **Endpoints**: `GET /api/perfil`, `PUT /api/perfil` (cria ou atualiza), `GET /api/perfil/plano`. Enums em texto
  no JSON. Idade calculada no fuso de Brasília.
- **PWA**: depois do login, se não tem perfil abre "Vamos montar seu plano"; depois mostra a tela inicial com a meta
  do dia, a barra de proteína/carboidrato/gordura, água e IMC, e o botão "Editar perfil". Aceita vírgula nos números.
- **Testes**: 57 passando (24 da calculadora, 10 do perfil pela API, mais os anteriores).
- Conferido no navegador: validação do formulário (o erro some ao corrigir o campo), plano com os mesmos números dos
  testes, editar perfil, bloqueio com condição de saúde, celular (375 px) no tema claro e escuro. Corrigido no
  caminho: o formulário passava da largura do celular (fieldset + select). Conta de teste apagada depois.

### Fase 2 · treino (feita em 30/11/2026, sem commit ainda)
- **Base de exercícios própria** (`CatalogoExercicios`, 53 exercícios, texto escrito para o app, em português):
  nome, músculo principal e secundários, equipamento, composto/isolado, por repetições ou por tempo, 3 passos de
  execução e uma dica. Fica no código (versionada); o banco guarda só o `slug`. **A wger não foi usada**: licença
  CC-BY-SA (atribuição e compartilhar igual), poucos nomes em português e lista de músculos diferente da que o
  corpo 3D vai usar. Dá para importar depois se faltar variedade.
- **Músculos** (os mesmos do corpo 3D da Fase 6): peitoral, costas, trapézio, ombros, bíceps, tríceps, antebraços,
  abdômen, lombar, glúteos, quadríceps, posteriores da coxa, panturrilhas, adutores.
- **Divisão pelos dias** (`GeradorTreino`, fichas escolhidas à mão): 1 dia corpo inteiro; 2 corpo inteiro AB;
  3 ABC (empurrar, puxar, pernas); 4 superior/inferior ABCD; 5 ABCDE (superior, inferior, empurrar, puxar, pernas);
  6 e 7 ABC duas vezes (no 7, aviso para descansar um dia).
- **Séries e repetições pelo objetivo** (composto / isolado): ganhar massa 4×6–10 (2 min) / 3×10–12 (75 s);
  emagrecer 3×8–12 (90 s) / 3×12–15 (60 s); manter 3×8–12 / 3×10–12; saúde 3×10–12 / 2×12–15.
  Prancha e prancha lateral: 3 × 30–45 s.
- **Progressão de carga** (`ProgressaoCarga`, progressão dupla): todas as séries no máximo da faixa → sobe
  (+5 kg composto de perna, +2 kg halter, +4 kg kettlebell, +2,5 kg o resto); nenhuma série no mínimo → baixa;
  senão mantém e tenta +1 repetição. Peso do corpo: mais repetições (ou +5 s). Carga de trabalho = a maior carga com
  pelo menos o mínimo de repetições (aquecimento não atrapalha).
- **Banco** (migração `PlanoDeTreino`): `PlanosTreino` (1 por pessoa) → `FichasTreino` → `ItensFicha`;
  `SessoesTreino` → `SeriesRegistradas`. Gerar treino novo apaga o antigo mas **mantém o histórico** (a sessão guarda
  letra e nome da ficha). A ligação sessão→ficha não tem cascata (o SQL Server não aceita dois caminhos); o app zera
  antes de apagar.
- **Endpoints**: `GET /api/exercicios[?musculo=]`, `GET /api/exercicios/{slug}`, `.../alternativas`, `.../progresso`;
  `GET /api/treino`, `POST /api/treino/gerar`, `PUT /api/treino/itens/{id}` (trocar exercício, séries, faixa,
  descanso); `GET|POST /api/treino/sessoes`, `GET|DELETE /api/treino/sessoes/{id}`,
  `POST|DELETE .../series[/{id}]`, `POST .../finalizar`. Só um treino em andamento por vez (409 se tentar outro).
- **PWA**: barra de abas (Início, Treino, Perfil) com rotas por `#` (funciona no GitHub Pages). Aba Treino: próximo
  treino, bolinhas da semana, fichas, painel do exercício (como fazer, progresso, trocar, ajustar) e últimos treinos.
  Tela do treino: sugestão de carga já preenchida, última vez, séries feitas (apagar), **cronômetro de descanso**
  (conta pela hora de término, vibra e apita no fim, +15 s, pular) e resumo ao terminar. Início ganhou o cartão
  "Treino da semana". "Sair da conta" foi para a aba Perfil.
- **Testes**: 98 passando (26 de regras de treino, 16 de treino pela API).
- Conferido no navegador: montar ABC, trocar exercício (a lista esconde os que já estão na ficha), treino A com
  4 séries, terminar, próximo vira B, semana 1 de 3, treino A de novo sugere 42,5 kg (fez 10×40 kg nas 4),
  cronômetro chegando ao fim, celular no tema claro. Conta de teste apagada (cascata limpou treino e sessões).

### Fase 3 · nutrição e hábitos (em andamento, sem commit ainda)
**Hábitos (feito em 30/11/2026)**
- Tabela `RegistrosDiarios` (um por pessoa por dia, horário de Brasília): água (ml), sono (horas) e passos
  (informados à mão). Migração `Habitos`. Dá para editar de hoje até 60 dias atrás.
- **Metas**: água = a do plano da Fase 1 (35 ml/kg; com plano bloqueado, 35 ml/kg do mesmo jeito; sem perfil, 2 L);
  sono 7 h; passos 8.000.
- **Sequência**: dias seguidos batendo a meta de água; se hoje ainda não bateu, conta até ontem (o dia não acabou).
- **Endpoints**: `GET /api/habitos` (dia, metas, sequência, últimos 7 dias), `POST /api/habitos/agua` (soma ou
  desfaz, nunca fica negativo), `PUT /api/habitos/{data}` (sono e passos).
- **PWA** (tela inicial): cartão "Água hoje" com +250 ml, +500 ml, desfazer, barra de progresso, selo da sequência e
  colunas dos últimos 7 dias; cartão "Sono e passos de hoje".
- Corrigido no caminho: arredondamento bancário (`Math.Round` padrão do .NET transformava 7,25 h em 7,2); agora
  arredonda do jeito comum em sono, peso e carga.
- **Testes**: 108 passando (10 de hábitos). Conferido no navegador (meta 2,15 L para 62 kg, passar da meta mostra o
  selo, "9.200" passos vira 9200, celular no tema claro). Conta de teste apagada.

**TACO, diário e favoritas (feito em 30/11/2026; uso da TACO autorizado pelo Pedro)**
- **Fonte**: planilha oficial da TACO 4ª edição (NEPA/UNICAMP), link nepa.unicamp.br/publicacoes/tabela-taco-excel/
  (baixa o .xlsx direto, ~315 KB). A página não traz termos de uso; a fonte é citada no README e no app.
- **Conversão** (`ferramentas/taco_para_json.py`, só biblioteca padrão do Python): aba "CMVCol taco3" →
  `api/Folego.Api/Nutricao/Dados/taco.json` (178 KB, embutido na DLL). Por 100 g: kcal, proteína, carboidrato,
  gordura, fibra, sódio, cálcio, ferro, potássio, magnésio, zinco, vitamina C, colesterol. "NA" (não se aplica) e
  "Tr" (traço) viram 0; "*" (não analisado) vira vazio.
- **597 alimentos na TACO, 592 no app**: ficam de fora os 5 sem energia ou macros (leite de vaca integral, leite
  desnatado UHT, iogurte de abacaxi, coco verde cru, aguardente). Não inventamos valores. Para o leite, dá para
  usar outro item ou, no futuro, alimentos cadastrados pela pessoa.
- **Busca** (`CatalogoAlimentos.Pesquisar`): sem acento e sem diferenciar maiúsculas, todas as palavras precisam
  começar uma palavra do nome ("feijao cozido" acha "Feijão, carioca, cozido"; "ovo" não acha "…novo…").
- **Diário** (tabela `RegistrosAlimentos`): dia + refeição (café da manhã, almoço, lanche, jantar, ceia) + alimento +
  gramas. Os nutrientes são calculados na hora pela TACO (não ficam copiados no banco). Metas do dia = plano da
  Fase 1. Dá para editar gramas, trocar de refeição e apagar.
- **Refeições favoritas** (tabelas `RefeicoesFavoritas` e `ItensFavorita`): salva o que foi registrado numa refeição
  ("Salvar como favorita") e registra tudo de novo com um toque, em qualquer refeição.
- **Refatoração**: `Comum/Calendario` (hoje e início da semana no horário de Brasília, janela de 60 dias) e
  `Perfis/ServicoPlano` (plano a partir do perfil), usados por perfil, treino, hábitos e diário.
- **Endpoints**: `GET /api/alimentos?busca=`, `GET /api/alimentos/{id}`; `GET|POST /api/diario`,
  `PUT|DELETE /api/diario/{id}`; `GET|POST /api/favoritas`, `POST /api/favoritas/do-diario`,
  `DELETE /api/favoritas/{id}`, `POST /api/favoritas/{id}/registrar`. Migração `Nutricao`.
- **PWA**: aba **Alimentação** (4 abas agora): dia (com ‹ › para dias anteriores), calorias e macros do dia contra a
  meta, as 5 refeições, busca na TACO com prévia das calorias e porções rápidas (50/100/150/200 g), editar/remover,
  favoritas com "Registrar em" (sugere a refeição pela hora).
- **Testes**: 122 passando (14 de nutrição). Conferido no navegador: busca "arroz cozido", 150 g = 192 kcal,
  feijão, favorita "Almoço de sempre" registrada no jantar com um toque, editar para 200 g, dia anterior, celular
  no tema escuro. Conta de teste apagada.

**Sugestão de cardápio do dia (feito em 30/11/2026)** — `GeradorCardapio`, sem IA:
- Divide a meta: café 25%, almoço 35%, lanche 10%, jantar 25%, ceia 5%. Cada refeição tem "partes" (café:
  carboidrato, proteína, fruta; almoço e jantar: carboidrato, leguminosa, proteína, legumes, salada; lanche: fruta +
  complemento; ceia: algo leve) com opções escolhidas à mão na TACO (ids no código).
- A opção de cada parte gira com o dia (o jantar começa em outro ponto para não repetir o almoço); o mesmo dia
  sempre dá o mesmo cardápio. As porções ajustáveis crescem até um limite por parte (carboidrato 2,5×,
  fruta 2×, proteína 1,5×) e o que sobra vai para as outras partes.
- Restrições do perfil (vegetariano, vegano, sem lactose, sem glúten) e alergias (texto livre, separado por vírgula)
  tiram opções. Tofu não conta como laticínio.
- **Sem perfil → não sugere; plano bloqueado (gravidez, transtorno alimentar etc.) → não sugere** (409 com a
  orientação). Texto fixo: "não é uma dieta prescrita".
- `GET /api/cardapio`, `POST /api/cardapio/registrar` (põe a refeição sugerida no diário).
- PWA: "Sugestão de cardápio para o dia" (abre e fecha) na aba Alimentação, com "Registrar no almoço" etc.
- Corrigido no caminho (visto no navegador): porções absurdas (375 g de tofu, 375 g de morango) quando a opção do dia
  é pouco calórica → limite por parte; "Registrar no ceia" → "na ceia".
- **Limite conhecido**: em dias com opções pouco calóricas (ex.: tofu) o total fica até ~15% abaixo da meta e a porção
  de arroz pode chegar a 375 g. Melhorar com opções mais calóricas ou uma parte extra quando a meta é alta.

**Falta na Fase 3**: ~~notificações (lembrete de água)~~ feitas em 01/12/2026 (ver "Notificações Web Push").

### Fase 4 · calendário, plano adaptativo e economia (feita em 30/11/2026, sem commit ainda)
- **Check-in semanal** (tabela `Checkins`, um por dia; registrar de novo no mesmo dia corrige): peso, cintura
  (opcional) e observação. O peso do perfil passa a ser o do check-in mais recente. Próximo check-in = último + 7 dias.
- **Plano adaptativo** (`PlanoAdaptativo`): tendência = regressão linear dos check-ins dos últimos 35 dias (precisa
  cobrir ≥ 14 dias). Regras: emagrecer → perda > 1%/sem: +150 kcal; < 0,25%/sem: −100. Ganhar massa → ganho
  > 0,5%/sem: −100; < 0,1%/sem: +100. Manter/saúde → variação > 0,25%/sem corrige ±100. No máximo 1 ajuste por
  semana, total entre −500 e +500 (`Perfil.AjusteKcal`), o mínimo seguro da Fase 1 continua valendo, e trocar de
  objetivo zera o ajuste. Cada ajuste fica guardado com o motivo (tabela `AjustesPlano`). Migração
  `CheckinsEPlanoAdaptativo`.
- **Calendário do mês** (`GET /api/calendario?mes=AAAA-MM`): por dia, treinos (letras das fichas), check-in, água
  (e se bateu a meta), kcal do diário, sono e passos; resumo do mês.
- **Economia** (`/api/economia`, tabelas `ConfiguracoesEconomia` e `GastosSuplementos`, migração `Economia`):
  custo por treino (mensalidade ÷ treinos terminados no mês), economia cozinhando ((delivery − refeição em casa) ×
  almoços e jantares registrados no diário, considerados feitos em casa) e gastos com suplementos.
- **PWA**: cartão "Check-in semanal" na tela inicial (destaca quando está na hora) com atalhos para Calendário e
  Economia; tela de check-in (formulário, tendência, ajuste atual, gráfico do peso em SVG, histórico de ajustes com
  o motivo, histórico de pesagens); calendário em grade com marcas (treino, check-in, água) e detalhe do dia; tela
  de economia (preços em R$ com vírgula, suplementos).
- **Testes**: 157 passando (25 do plano adaptativo/check-in, 2 do calendário, 3 da economia, 10 do cardápio).
- Conferido no navegador: check-in pela tela com perda de ~1,1 kg/semana → "+150 kcal" com o motivo e meta de
  2.410 kcal; calendário com treino, 3 check-ins, água e kcal; economia R$ 119,90 por treino e R$ 27,50
  economizados. Corrigido: "Novembro **De** 2026" (CSS capitalizava todas as palavras). Conta de teste apagada.
- **Falta na Fase 4**: avisos por notificação (lembrar do check-in, dos treinos) — Web Push, junto com a Fase 3.

### Fase 5 · dicas, receitas e resumo semanal (feita em 30/11/2026, sem commit ainda) — tudo sem IA
- **Coleta comum** (`Engajamento/ServicoMetricas`): junta num período (horário de Brasília) água, sono, passos, diário
  (kcal, proteína, fibra), treinos (quantidade e volume), check-ins, metas do plano, restrições, último treino,
  check-in pendente e sequência de água. Usada pelas dicas e pelo resumo.
- **Dicas do dia** (`RegrasDicas`, `GET /api/dicas`): ~15 regras com prioridade (perfil incompleto, check-in
  pendente, pouca água ontem, sequência de água, noite curta, proteína baixa com exemplos que respeitam
  vegano/vegetariano, passou das calorias "sem culpa", comeu pouco, fibras, treinos atrasados ou parados, meta de
  treinos cumprida, poucos passos) + 10 dicas gerais em rodízio. Sempre 3, sem repetir categoria. Tom de incentivo,
  sem diagnóstico.
- **Receitas fit** (`CatalogoReceitas`, 16 receitas escritas para o app, incluindo o **cookie fit de banana e
  aveia**): ingredientes com id da TACO (nutrientes calculados por porção) e itens só de texto (sal, canela);
  modo de preparo e dica. Filtradas pelas restrições e alergias do perfil (`todas=true` mostra todas, marcando),
  ordenadas pelo objetivo (ganhar massa: mais proteína primeiro; emagrecer: menos calorias). "Comi esta receita"
  registra as porções no diário, ingrediente por ingrediente. A TACO não tem cacau em pó, quinoa nem pasta de
  amendoim (ficaram de fora). `GET /api/receitas`, `GET /api/receitas/{slug}`, `POST /api/receitas/{slug}/registrar`.
- **Resumo semanal** (`ResumoSemanal`, `GET /api/resumo-semanal?semana=atual|anterior`): segunda a domingo; treinos
  (feitos/meta, volume), dias na meta de água, sono médio, passos, alimentação (dias no diário, médias de kcal e
  proteína), peso nos check-ins; destaques, pontos de atenção e mensagem por modelo (com o primeiro nome).
- **PWA**: cartão "Dicas de hoje" no topo da tela inicial (com "Ver o resumo da semana"); botão "Receitas fit" na aba
  Alimentação → lista com filtro por categoria e tela da receita (valores por porção, ingredientes, preparo,
  registrar no diário); tela do resumo (esta semana / semana passada).
- **Testes**: 178 passando (8 de receitas, 13 de dicas e resumo). Conferido no navegador: dicas vindas dos dados de
  ontem (1 de 2,8 L de água, 5,5 h de sono, check-in), receitas ordenadas por proteína, cookie registrado no lanche,
  resumo da semana. Corrigido: resumo reclamava de proteína na segunda-feira com um só lanche registrado (agora só com
  a semana fechada ou 3+ dias no diário); plurais ("1 dias").

### Motor sem telas (01/12/2026, sem commit) — decisão do Pedro: focar no mecanismo; as telas vêm na fase do visual
Tudo abaixo é só API + regras + testes (275 passando). Nenhuma tela nova foi feita.

**Fase 6 (só os dados do corpo 3D)** — `GET /api/treino/musculos?dias=7` (`AnaliseMusculos`): séries por músculo
(1 no principal, 0,5 em cada secundário) e volume, só de treinos terminados; status Esquecido (0), Pouco (< 4),
Treinado (4–20), Muito (> 20); lista dos esquecidos. O mapa 3D de Betim foi abandonado.

**Fase 7 · gamificação** (`Gamificacao`, `ServicoProgresso`, `GET /api/progresso`):
- Pontos: treino 50, check-in 30, dia na meta de água 10, dia com diário 10, conquista 100. Nível N a partir de
  100 × (N − 1)² pontos (Iniciante, Constante, Dedicado, Atleta, Lenda).
- Sequências: água, diário, semanas batendo a meta de treinos (a semana atual só conta se já bateu), check-ins
  (até 8 dias entre eles).
- 17 conquistas (primeiro treino, 10/50/100 treinos, semana completa, 4 semanas seguidas, recorde pessoal de carga,
  10 toneladas, check-ins, água 7/30 dias, diário 7/30 dias, favorita, meta de peso, dupla), com progresso
  (atual/alvo). Ficam guardadas com a data (tabela `Conquistas`) e voltam como "nova" na primeira consulta.
- Meta de peso: progresso do primeiro check-in até o `PesoMetaKg` do perfil.

**Fase 7 · modo casal** (`/api/casal`, tabelas `Parcerias`, `ConvitesParceria`, `Desafios`):
- Convite com código de 6 caracteres (7 dias, uso único); aceitar forma a dupla. Cada pessoa em no máximo uma dupla.
- Desafios (até 3 ativos): água (dias na meta), treinos, passos ou dias de diário; **competição** (quem faz mais) ou
  **cooperação** (meta somada); padrão até domingo ou 1–31 dias. Placar calculado na hora com os dados de cada um.
- **Privacidade**: o parceiro vê só o nome e os números do desafio. Desfazer a dupla apaga os desafios.
- A dupla liga duas contas sem cascata (limite do SQL Server): apagar a conta remove a dupla antes.

**Privacidade (LGPD)**:
- `GET /api/conta/exportar`: arquivo JSON com todos os dados (do parceiro, só o nome).
- `POST /api/conta/apagar` (pede a senha): apaga a conta e tudo em cascata; o token antigo deixa de valer.
- Limite de 10 tentativas por minuto por IP em entrar/cadastrar/renovar/demo (`Seguranca:TentativasAuthPorMinuto`),
  além do bloqueio de 5 senhas erradas. Atrás do proxy do Azure, o IP vem do `X-Forwarded-For`
  (`UseForwardedHeaders`).
- Pendente para o deploy: criptografia dos dados de exame além da do Azure SQL (TDE, ligada por padrão).

**Fase 8 · exames sem IA** (`/api/exames`, tabelas `Exames` e `ResultadosExames`, `CatalogoMarcadores`):
- 18 marcadores (hemograma, ferro, glicemia, lipídios, tireoide, vitaminas D e B12, rins, fígado, potássio) com
  explicação simples. A pessoa digita o valor e a **faixa do próprio laboratório**; sem faixa, o app não julga.
- Status Abaixo/Normal/Acima; "muito alterado" (mais de uma largura de faixa fora, ou 50% além de um limite único)
  → aviso destacado para procurar o médico. Histórico por marcador; próximo check-up = último exame + 12 meses.
- Orientações (`/api/exames/orientacoes`): para o resultado mais recente fora da faixa, texto fixo (sempre cita o
  médico, nunca remédio ou suplemento) e, quando faz sentido, os 6 alimentos da TACO mais ricos no nutriente
  (ferro, fibras, potássio…), respeitando restrições e tirando o que não se come cru.
- **Sem leitura automática** (decisão do Pedro em 04/12/2026): nada de enviar PDF/foto nem IA. A Fase 8 está completa.

**Dados de demonstração** (`Demo/GeradorDemo`, comando `criar-demo`, `POST /api/auth/demo`):
- "Alex Demo" (`demo@folego.invalid`, domínio reservado), 8 semanas: ~4 treinos por semana com a carga subindo pela
  progressão real, check-ins com o plano adaptativo rodando (ajuste de +150 kcal no começo), diário a partir do
  cardápio (~85% dos dias), água/sono/passos, 2 favoritas, economia, 2 exames (ferritina baixa melhorando).
  No banco local: nível 6, 3.430 pontos, 10 conquistas.
- Entrar sem senha só com `Demo:Habilitado = true` (ligado em Development). A conta demo não pode ser apagada nem
  formar dupla. Rodar o comando de novo recria tudo a partir de hoje.

**Notificações Web Push** (`Notificacoes/`, `/api/notificacoes`, tabelas `InscricoesPush`, `PreferenciasLembretes`,
`LembretesEnviados`) — ordem escolhida pelo Pedro em 01/12/2026: Push → deploy → Groq (o Groq saiu em 04/12/2026).
- **Sem biblioteca de terceiros**: a cifra da mensagem (RFC 8291, aes128gcm: ECDH P-256 + HKDF + AES-128-GCM) e a
  assinatura do servidor (VAPID, RFC 8292: JWT ES256) usam só o que vem no .NET. Teste com o **exemplo oficial da
  RFC 8291** (bate byte a byte) e um "navegador de teste" que decifra a mensagem como o Chrome faria.
- **Chaves VAPID** fora do código: `dotnet run --project api/Folego.Api -- gerar-chaves-push` imprime o par; no PC
  vão para o `user-secrets` (`UserSecretsId` = `folego-api`), no Azure para `WebPush__ChavePublica` e
  `WebPush__ChavePrivada`. Sem chaves, as notificações ficam desligadas e o resto funciona.
- **Segurança**: só aceita endereços HTTPS dos serviços de push dos navegadores (Google, Mozilla, Apple, Microsoft),
  para ninguém usar o servidor para chamar outros sites (SSRF); chave do navegador conferida na curva P-256.
  Máximo de 10 aparelhos por pessoa; o mesmo aparelho em outra conta passa para ela; 404/410 do serviço apaga a
  inscrição; 5 erros seguidos também. A demonstração (conta compartilhada) não recebe notificações.
- **Lembretes** (`RegrasLembretes`, horário de Brasília, preferências por pessoa):
  - Água: entre início e fim (padrão 9h–21h), a cada N horas (padrão 2), só se estiver atrás do ritmo esperado
    (meta proporcional ao tempo, com folga de um copo de 250 ml).
  - Treino: no horário escolhido (padrão 18h, vale por 3 h), se falta treino na semana e hoje não teve. Depois de
    um dia de treino, só lembra se hoje for necessário para fechar a meta (o descanso também conta).
  - Check-in: no dia e horário escolhidos (padrão domingo 10h), se o último foi há 7 dias ou mais.
  - Cada lembrete fica gravado com chave única (pessoa, tipo, dia, janela): dois disparos juntos não repetem.
    Histórico de 30 dias, incluído na exportação da LGPD (dos aparelhos, só o serviço e as datas).
- **Disparo**: comando `processar-lembretes` (roda uma vez e sai) para o **job com horário do Container Apps**
  (a API desliga sem uso, então não dá para depender de um timer dentro dela). No PC, `Lembretes:RodarNaApi`
  liga um serviço em segundo plano que faz o mesmo a cada minuto.
- **PWA**: `web/public/push-sw.js` (importado pelo service worker gerado) mostra a notificação e abre a tela certa
  ao tocar; `api.ts` ganhou `ativarNotificacoes`, `desativarNotificacoes`, `sincronizarNotificacoes` (ao abrir o app)
  e `sairDaConta` (o aparelho para de receber ao sair). **O botão de ativar fica para a fase do visual.**
- Teste real em 01/12/2026: Chrome em `localhost:4173` (`vite preview`, onde o service worker roda), inscrição no
  FCM do Google e envio aceito (201). O navegador embutido do Claude bloqueia notificações, por isso o Chrome.

**Preparação do deploy (04/12/2026)** — pronto para publicar assim que o Azure para Estudantes estiver ativo.
Passo a passo da primeira vez: `infra/README.md`.
- **Imagem** (`api/Dockerfile`): build em duas etapas (SDK → só o runtime do ASP.NET), usuário sem privilégio,
  porta 8080. A mesma imagem roda a API e os jobs (`migrar`, `processar-lembretes`), só muda o comando.
- **Chaves do login no banco** (tabela `DataProtectionKeys`): o contêiner é recriado a cada deploy e desliga sem
  uso; com as chaves no disco dele, cada reinício deslogaria todo mundo. Teste: token emitido por uma instância da
  API vale numa instância nova com o mesmo banco.
- **Migração no deploy**: comando `migrar` (aplica as pendentes e sai), rodado como job manual **antes** de trocar a
  versão da API. Se falhar, a API continua na versão anterior. Migrações precisam ser compatíveis com a versão
  anterior (por alguns segundos a antiga roda com o banco novo).
- **Infraestrutura como código** (`infra/main.bicep` + `main.bicepparam`, validados com `bicep lint`): Azure SQL
  Basic (backup local, firewall só para serviços do Azure), Log Analytics com teto diário, ambiente do Container
  Apps, API (0 a 1 réplica, sondas `/health` e `/health/ready`), job `migrar` (manual) e job dos lembretes
  (a cada 15 min). Os segredos vêm de variáveis de ambiente, nunca de arquivo.
- **Workflow `deploy.yml`**: roda quando o CI passa na `main` (ou à mão). Imagem no ghcr.io → job `migrar` →
  API nova → job dos lembretes → confere `/health/ready` → PWA no GitHub Pages (`VITE_API_URL`, `VITE_BASE`).
  Login no Azure por **OIDC com identidade gerenciada** (sem senha no GitHub; o diretório da PUC costuma bloquear o
  registro de aplicativos). Desligado até a variável `DEPLOY_HABILITADO` = `true`.
- **CI ganhou o job "Imagem Docker"**: monta a imagem e testa contra um SQL Server (migrar duas vezes, chaves do
  push, `/health/ready`, `/api/status`, disparo dos lembretes com o fuso de Brasília). Sem Docker no PC (não há
  WSL), a imagem só é testada no GitHub Actions: **conferir no primeiro push**.
- **Produção** (`appsettings.json`): CORS só para `https://cruzpedro-dev.github.io`; sem log de SQL. Testado no PC
  em modo Production: saúde ok, OpenAPI e demo desligados (a demo liga pela infraestrutura), CORS recusa outras
  origens.
- Melhorias para depois: banco sem senha (identidade gerenciada no SQL) e criptografia das chaves do login e dos
  exames além do TDE.

## 9. Lançamento (checklist)
- [ ] Varredura de segredos e dados reais no histórico antes de tornar o repositório público
- [ ] Perfil demo fictício carregado e com botão "Entrar como demonstração"
- [ ] README PT/EN: o que é, GIFs, arquitetura, como rodar, avisos de saúde
- [ ] Vídeo de 30–60 s mostrando o app no celular
- [ ] Post no LinkedIn + cartão no portfólio (área `backend` + `web`)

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
- **IA**: nenhuma. Em 27/11/2026 ficou só o Groq nos exames; em 04/12/2026 o Pedro tirou também essa parte. Foto do
  prato trocada por refeições favoritas.
- **Hospedagem**: decidida em 27/11/2026 (seção 6.2): Container Apps + Azure SQL Basic + GitHub Pages.
  **Falta o Pedro ativar o Azure para Estudantes** e mandar as regiões liberadas.
- **Outras ideias do Pedro** para encaixar (ele disse em 27/11/2026 que tem mais).
- Depois: preço e serviços das academias, abrir para outras pessoas, Play Store.
