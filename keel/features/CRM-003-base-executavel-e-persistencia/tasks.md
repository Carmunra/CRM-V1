# Tarefas — CRM-003/004

Requisitos: `requirements.md` · Design: `design.md`
Status: aprovação confirmada em conversa em 2026-11-26; registro mantido pelo Codex.

## T1 — Configurar persistência PostgreSQL na API

Covers: R2, R3, R4 / AC-1.2, AC-1.3
Files: `src/Renaissance.Api/Renaissance.Api.csproj`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/appsettings*.json`, `src/Renaissance.Api/Data/`, `src/Renaissance.Api/Migrations/`, `.config/dotnet-tools.json`
Test first: teste de integração de readiness retorna não-2xx sem banco disponível e sucesso com PostgreSQL conectado; teste de migração verifica tabelas/índices do Bloco A em banco vazio.
Verification: `dotnet tool restore`; `dotnet test Renaissance.Crm.sln`; `dotnet ef database update --project src/Renaissance.Api/Renaissance.Api.csproj --startup-project src/Renaissance.Api/Renaissance.Api.csproj`; readiness consultada com `Invoke-RestMethod http://localhost:5150/api/ready`.
Done when: API conecta ao Postgres configurado; migration inicial aplica em banco limpo; tabelas `core.usuarios`, `core.configuracoes_empresa` e `core.logs_auditoria` (ou schema confirmado) existem com restrições previstas.
Depends on: decisão de arquitetura e schema aprovada.

## T2 — Registrar auditoria append-only no acesso da aplicação

Covers: R5 / AC-1.5
Files: `src/Renaissance.Api/Data/`, `src/Renaissance.Api.Tests/` (ou projeto de testes acordado), migration inicial
Test first: teste grava evento com autor, entidade, ação, dados anterior/novo e horário; o acesso de auditoria oferecido pela aplicação não tem operação de update/delete.
Verification: `dotnet test Renaissance.Crm.sln`.
Done when: evento persiste e pode ser lido; FK e comportamento de inserção cobertos; sem endpoint de negócio ou mutação de cadastro nesta história.
Depends on: T1.

## T3 — Fechar execução local e documentar comandos verificados

Covers: R1-R3 / AC-1.1, AC-1.2, AC-1.4
Files: `docker-compose.yml`, `README.md`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/wwwroot/`
Test first: verificação automatizada da rota de saúde/readiness e smoke test de startup com banco disponível.
Verification: `docker compose up -d database`; `dotnet tool restore`; `dotnet ef database update --project src/Renaissance.Api/Renaissance.Api.csproj --startup-project src/Renaissance.Api/Renaissance.Api.csproj`; `dotnet build Renaissance.Crm.sln`; `dotnet test Renaissance.Crm.sln`; `dotnet run --project src/Renaissance.Api/Renaissance.Api.csproj`; `Invoke-RestMethod http://localhost:5150/api/health`; `Invoke-RestMethod http://localhost:5150/api/ready`.
Done when: um clone limpo pode seguir os passos documentados para iniciar banco e aplicação, aplicar migrations e confirmar UI/API; README contém somente comandos efetivamente executados e resultados registrados.
Depends on: T1, T2.

## Progresso

### T1

Status: pendente
RED: não executado
GREEN: não executado
Review: pendente

### T2

Status: pendente
RED: não executado
GREEN: não executado
Review: pendente

### T3

Status: pendente
RED: não executado
GREEN: não executado
Review: pendente

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | smoke test de inicialização e README atualizado após execução | pendente |
| R2 | teste de readiness com banco ligado/desligado | pendente |
| R3-R4 | migration em PostgreSQL vazio e inspeção de tabelas/constraints | pendente |
| R5 | teste de persistência append-only | pendente |

