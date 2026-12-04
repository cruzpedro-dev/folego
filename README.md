# Fôlego

[![CI](https://github.com/cruzpedro-dev/folego/actions/workflows/ci.yml/badge.svg)](https://github.com/cruzpedro-dev/folego/actions/workflows/ci.yml)

App de saúde que junta num lugar só o que hoje fica espalhado em vários apps: nutrição, treino, água,
hábitos e exames, com um plano que se ajusta sozinho aos seus dados.

> **Em desenvolvimento (Fase 0: fundação).** O planejamento completo está em [PLANEJAMENTO.md](PLANEJAMENTO.md).

> ⚠️ O Fôlego **não substitui médico, nutricionista nem educador físico**.

## Tecnologias

| Parte | Tecnologia |
|---|---|
| Telas | PWA em React + TypeScript + Vite (`web/`) |
| API | ASP.NET Core (.NET 10) + Entity Framework Core (`api/`) |
| Banco | SQL Server (LocalDB no PC, Azure SQL em produção) |
| Testes | xUnit (`tests/`) |

## Estrutura

```
folego/
├── api/Folego.Api/        API em C#
├── tests/Folego.Api.Tests/ testes da API
├── web/                   PWA (React + TypeScript)
├── infra/                 infraestrutura no Azure (Bicep) e passo a passo do deploy
├── Folego.slnx            solução .NET
└── PLANEJAMENTO.md        planejamento do projeto
```

## Como rodar no PC

Pré-requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js LTS](https://nodejs.org)
e SQL Server LocalDB (vem com o SQL Server Express).

**API** (fica em http://localhost:5091):

```powershell
dotnet run --project api/Folego.Api --launch-profile http
```

**PWA** (fica em http://localhost:5173), em outro terminal:

```powershell
cd web
npm install
npm run dev
```

**Criar um convite** (as contas só são criadas por convite):

```powershell
dotnet run --project api/Folego.Api -- criar-convite [email] [dias]
```

O código aparece uma vez só. Para entrar com ele, abra `http://localhost:5173/?convite=CODIGO` ou toque em
"Tenho um convite" na tela de entrada.

**Testes** (criam e apagam um banco próprio no LocalDB):

```powershell
dotnet test
```

### Endereços úteis da API

| Endereço | O que faz |
|---|---|
| `/api/status` | Nome e versão do app |
| `/health` | A API está de pé |
| `/health/ready` | A API consegue falar com o banco |
| `/api/auth/registrar` | Cria a conta (precisa de convite) |
| `/api/auth/entrar` | Entra e devolve o token |
| `/api/auth/renovar` | Troca o refresh token por um token novo |
| `/api/auth/eu` | Dados de quem está logado |
| `/api/perfil` | Lê (`GET`) ou salva (`PUT`) o perfil e as metas |
| `/api/perfil/plano` | Meta de calorias, proteína/carboidrato/gordura, água e IMC |
| `/api/exercicios` | Base de exercícios (como fazer, alternativas, progresso) |
| `/api/treino` | Divisão de treino (fichas), montar e ajustar |
| `/api/treino/sessoes` | Treinos feitos: séries, carga, sugestão de progressão |
| `/api/habitos` | Água, sono e passos do dia, metas e sequência |
| `/api/alimentos` | Busca na Tabela TACO |
| `/api/diario` | Diário de refeições do dia, com totais e metas |
| `/api/favoritas` | Refeições favoritas (registrar de novo com um toque) |
| `/api/cardapio` | Sugestão de cardápio do dia (regras, sem IA) |
| `/api/checkins` | Check-in semanal e ajuste automático da meta |
| `/api/calendario` | O que foi feito em cada dia do mês |
| `/api/economia` | Custo por treino, economia cozinhando, suplementos |
| `/api/receitas` | Receitas fit (filtradas pelas restrições), registrar no diário |
| `/api/dicas` | Três dicas do dia, por regras |
| `/api/resumo-semanal` | Resumo da semana com destaques e pontos de atenção |
| `/api/treino/musculos` | Séries por músculo na semana (base do corpo 3D) |
| `/api/progresso` | Pontos, nível, sequências, meta de peso e conquistas |
| `/api/casal` | Modo casal: convite, dupla e desafios |
| `/api/exames` | Exames de sangue: resultados, histórico e orientações |
| `/api/notificacoes` | Notificações: aparelhos, preferências dos lembretes e envio de teste |
| `/api/conta` | Exportar todos os dados e apagar a conta (LGPD) |
| `/api/auth/demo` | Entrar como demonstração (se `Demo:Habilitado`) |
| `/openapi/v1.json` | Documentação da API (só no PC) |

**Perfil de demonstração** (8 semanas de dados fictícios):

```powershell
dotnet run --project api/Folego.Api -- criar-demo
```

**Notificações** (lembretes de água, treino e check-in por Web Push). Gere as chaves VAPID uma vez e guarde no
user-secrets (fora do repositório):

```powershell
dotnet run --project api/Folego.Api -- gerar-chaves-push
```

O comando imprime os dois `dotnet user-secrets set` para copiar. No PC, a API confere os lembretes a cada minuto.
Em produção, quem roda é um job com horário: `dotnet Folego.Api.dll processar-lembretes`. O service worker só
funciona no build (`npm run build` e `npm run preview`, em http://localhost:4173).

**Publicar** (Azure Container Apps + Azure SQL + GitHub Pages): ver [infra/README.md](infra/README.md).
A imagem da API sai de `api/Dockerfile`:

```powershell
docker build -f api/Dockerfile -t folego-api .
```

## Fontes de dados

- **Alimentos**: TACO - Tabela Brasileira de Composição de Alimentos, 4ª edição revisada e ampliada.
  NEPA/UNICAMP, Campinas, 2011. Convertida para JSON por `ferramentas/taco_para_json.py`
  (`api/Folego.Api/Nutricao/Dados/taco.json`). Os 5 alimentos sem energia ou macros na tabela ficam de fora.
- **Exercícios**: base própria do Fôlego, escrita para o app (`api/Folego.Api/Treinos/CatalogoExercicios.cs`).

## Privacidade

Dados de saúde são sensíveis (LGPD). Este repositório tem **só código**: nenhum dado real, nenhuma chave.
As chaves ficam em variáveis secretas, nunca no código.
