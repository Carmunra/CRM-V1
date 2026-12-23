# Tarefas — CRM-047

Requisitos: `requirements.md` · Design: nenhum
Status: concluída

## T1 — Documentar guia de implantação de instância separada (Prime Beauty)

Covers: R3 / AC-3.1
Files: `docs/Implantacao - Instancia Separada (Prime Beauty).md`, `keel/features/CRM-047-implantacao-prime-beauty/tasks.md`
Test first: Verificar que o guia cobre todas as variáveis obrigatórias (`DATABASE_URL`, `Database__AutoMigrate`, `Auth__JwtSigningKey`, `AllowedHosts`, `BootstrapAdmin__*`, `Branding__*`) e não contém segredos.
Verification: `git status -sb` e `node --test keel/tests/*.test.mjs`
Done when: Guia revisado, commitado e enviado para a `main`.
Depends on: —

## T2 — Provisionar projeto prime-beauty-crm no Railway (Postgres + API + domínio + variáveis)

Covers: R1 / AC-1.1; R2 / AC-2.1, AC-2.2
Files: `keel/features/CRM-047-implantacao-prime-beauty/tasks.md` (registro de evidências sem segredos)
Test first: Confirmar que `prime-beauty-crm` não existe ainda em `list-projects`, provisionar `Postgres` e `prime-beauty-crm-api` conectados a `Carmunra/CRM-V1` (`main`), gerar domínio e configurar variáveis isoladas.
Verification: Deploy com status `SUCCESS` no Railway e resposta HTTP 200 em `GET https://{dominio}/api/health` e `GET https://{dominio}/api/branding` retornando `"Prime Beauty"`.
Done when: Instância `prime-beauty-crm` online, saudável, isolada e pronta para login e prospecção.
Depends on: T1

## Progresso

### T1

Status: concluída
RED: guia de implantação para instância separada inexistente em `docs/`
GREEN: criado `docs/Implantacao - Instancia Separada (Prime Beauty).md` sem segredos + `node --test keel/tests/*.test.mjs` (1 aprovado, 0 falhas)
Review: revisadas todas as variáveis obrigatórias (`DATABASE_URL`, `Database__AutoMigrate`, `Auth__JwtSigningKey`, `AllowedHosts`, `BootstrapAdmin__*`, `Branding__*`) e ausência de credenciais reais

### T2

Status: concluída
RED: `create-project` bloqueado pelo limite do plano gratuito; autorizado pelo usuário reaproveitar o projeto não utilizado `0f8c9d0e-a1b3-4d16-a72a-77b811b2bd0f` (serviço antigo removido)
GREEN: `Postgres` (`3757b62f-6bc8-4148-bfd6-16393fb80d2e`) deploy `3030bcc0-005b-491f-a524-20e6486365c8` `[SUCCESS]`; `prime-beauty-crm-api` (`78db6e1f-453e-4666-a4a0-873f825d2960`) deploy `69b5eaa4-1fa5-49a4-9e7f-7e335b0f9547` `[SUCCESS]`; `GET /api/health` -> `{"status":"ok","application":"Prime Beauty CRM"}`; `GET /api/ready` -> `{"status":"ready","database":"available"}`; `GET /api/branding` -> `{"brandName":"Prime Beauty","shortName":"PRIME BEAUTY","tagline":"Wholesale CRM","emailPlaceholder":"contato@primebeauty.com","logoUrl":null}`
Review: nenhuma credencial ou senha versionada; isolamento total em relação ao projeto `renaissance-crm`

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | Railway projeto `0f8c9d0e-a1b3-4d16-a72a-77b811b2bd0f` com `Postgres` e `prime-beauty-crm-api` dedicados | aprovado |
| R2 | Deploy `69b5eaa4-1fa5-49a4-9e7f-7e335b0f9547` `[SUCCESS]` + `/api/health`, `/api/ready`, `/api/branding` OK | aprovado |
| R3 | `docs/Implantacao - Instancia Separada (Prime Beauty).md` revisado sem segredos | aprovado |
