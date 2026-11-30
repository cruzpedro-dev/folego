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
| `/openapi/v1.json` | Documentação da API (só no PC) |

## Privacidade

Dados de saúde são sensíveis (LGPD). Este repositório tem **só código**: nenhum dado real, nenhuma chave.
As chaves ficam em variáveis secretas, nunca no código.
