# Tarefas — CRM-047

Requisitos: `requirements.md` · Design: nenhum
Status: rascunho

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

Status: pendente
RED: não executado
GREEN: não executado
Review: pendente

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | pendente | pendente |
| R2 | pendente | pendente |
| R3 | `docs/Implantacao - Instancia Separada (Prime Beauty).md` revisado sem segredos | aprovado |
