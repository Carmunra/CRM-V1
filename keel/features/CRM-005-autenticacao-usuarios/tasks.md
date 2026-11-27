# Tarefas - CRM-005

Requisitos: `requirements.md` · Design: `design.md`
Status: aprovado; registro mantido pelo Codex após confirmação explícita em conversa em 2026-11-26.

## T1 - Adicionar perfil persistido e migration versionada

Covers: R3, R5
Files: `src/Renaissance.Api/Data/`, `src/Renaissance.Api/Migrations/`, `src/Renaissance.Api.Tests/`
Test first: testar combinações de departamento/perfil permitidas e persistência do perfil após migration em banco vazio.
Verification: `dotnet test Renaissance.Crm.sln`
Done when: departamento e perfil são validados; VENDAS pode ser Comercial ou Gerente Comercial e ADM somente Administrativo.
Depends on: CRM-004.

## T2 - Implementar autenticação e sessão

Covers: R1-R3, R6 / AC-1.1 a AC-1.5, AC-1.7
Files: `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/Auth/`, `src/Renaissance.Api/Renaissance.Api.csproj`, `src/Renaissance.Api/appsettings*.json`, `src/Renaissance.Api.Tests/`
Test first: testes de conta válida, senha errada, usuário inexistente/inativo, chave ausente, CSRF inválido, expiração e conta desativada.
Verification: `dotnet test Renaissance.Crm.sln`
Done when: login emite JWT no cookie seguro, policies recebem identidade válida e nenhum segredo ou senha aparece em logs/respostas.
Depends on: T1.

## T3 - Implementar bootstrap e gestão administrativa de contas

Covers: R4-R5 / AC-1.3, AC-1.6
Files: `src/Renaissance.Api/Auth/`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api.Tests/`, `README.md`
Test first: testar bootstrap somente em banco sem usuários, senha não ecoada e operações de conta permitidas apenas a ADM autenticado.
Verification: `dotnet test Renaissance.Crm.sln`
Done when: bootstrap local cria primeira conta sem segredo padrão; ADM pode criar/editar/desativar usuários; alterações relevantes ficam auditadas.
Depends on: T2.

## T4 - Marcar a conta inicial como master global

Covers: R5, R7 / AC-1.8
Files: `src/Renaissance.Api/Data/`, `src/Renaissance.Api/Migrations/`, `src/Renaissance.Api/Auth/`, `src/Renaissance.Api.Tests/`
Test first: testar que bootstrap vazio cria exatamente um master; migration promove a conta ADM mais antiga somente se nenhum master existir; criar/editar usuário não aceita nem altera a marca.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`; `dotnet ef database update --project src/Renaissance.Api/Renaissance.Api.csproj --startup-project src/Renaissance.Api/Renaissance.Api.csproj`.
Done when: a marca está persistida, a conta inicial local vira master pela migration e nenhuma API normal consegue conceder ou remover esse privilégio.
Depends on: T3 e confirmação desta alteração de segurança.

## Progresso

### T1

Status: código implementado; verificação automatizada bloqueada pelo runner
RED: o primeiro teste não compilou porque o modelo de perfil ainda não existia
GREEN: build da solução passou; execução do teste não conectou ao testhost
Review: revisão do diff pendente

### T2

Status: código implementado; verificação automatizada bloqueada pelo runner
RED: testes de login e sessão compilam; execução não iniciou
GREEN: build da solução passou; execução do teste não conectou ao testhost
Review: revisão do diff pendente

### T3

Status: código implementado; verificação automatizada bloqueada pelo runner
RED: testes de bootstrap e gestão compilam; execução não iniciou
GREEN: build da solução passou; execução do teste não conectou ao testhost
Review: revisão do diff pendente

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | testes de login ativo/inválido/inativo | não executados: testhost indisponível |
| R2 | hash e verificação segura | coberto em código/teste; execução pendente |
| R3 | claims derivados do banco | coberto em código/teste; execução pendente |
| R4 | conta inativa e bootstrap sem default | coberto em código/teste; execução pendente |

### T4 - Master global

Implementado `master_global` com índice único parcial, bootstrap da primeira conta e migration `AddGlobalMaster`, que promove o ADM mais antigo somente quando ainda não existe master. A claim JWT e `/api/auth/me` refletem o valor persistido; a API de gestão comum não expõe esse campo para criação ou alteração.

Verificação: migration SQL gerado e revisado; teste Release do conjunto completo passou (35 aprovados, 0 falhas) e build Release passou (0 avisos, 0 erros). Testes cobrem bootstrap/marca, claims persistidas, policies e endpoints sales/admin. A aplicação da migration no PostgreSQL local ainda está pendente porque as variáveis de conexão existem apenas na sessão PowerShell do VS Code do usuário.

Estado: código e verificação automatizada concluídos; validar database update local antes de considerar T4 concluída.
