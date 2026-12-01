# Tarefas - CRM-006

Requisitos: `requirements.md` · Design: `design.md`
Status: aprovado; registro mantido pelo Codex após confirmação explícita em conversa em 2026-11-26.

## T1 - Configurar policies por departamento e perfil

Covers: R2-R3 / AC-1.2 a AC-1.7
Files: `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/Auth/`, `src/Renaissance.Api.Tests/`
Test first: testar chamada anônima (401), VENDAS em rota ADM (403), ADM em rota ADM (permitido), Comercial negado em edição cruzada e Gerente Comercial permitido.
Verification: `dotnet test Renaissance.Crm.sln`
Done when: departamento e perfil validados pela API; somente policies aprovadas permitem chamadas diretas HTTP.
Depends on: CRM-005.

## T2 - Proteger endpoints e alinhar navegação

Covers: R1, R4-R5 / AC-1.1 a AC-1.5
Files: `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/wwwroot/`, `src/Renaissance.Api.Tests/`, `README.md`
Test first: testar endpoints funcionais com token ausente, válido permitido e válido negado; verificar publicamente apenas health/readiness e estáticos necessários ao login.
Verification: `dotnet test Renaissance.Crm.sln`
Done when: todo endpoint de negócio existente possui policy explícita; menus correspondem às permissões sem serem o controle de acesso.
Depends on: T1.

## T3 - Aplicar exceção master global nas policies existentes

Covers: R3, R5 / AC-1.8
Files: `src/Renaissance.Api/Auth/`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api.Tests/`
Test first: testar master autenticado permitido em policies de vendas, gerência e administração; contas VENDAS/ADM sem marca mantêm as respostas permitidas/403 atuais; anônimo continua 401 e claim adulterada não concede acesso.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`.
Done when: todas as policies existentes usam a exceção central master emitida pelo servidor, com regressões cobrindo permissões de contas comuns.
Depends on: CRM-005 T4 e confirmação desta alteração de segurança.

## Progresso

### T1

Status: código implementado; verificação automatizada bloqueada pelo runner
RED: testes de policy compilam; execução não iniciou
GREEN: build da solução passou; execução do teste não conectou ao testhost
Review: revisão do diff pendente

### T2

Status: código implementado; verificação automatizada bloqueada pelo runner
RED: testes HTTP compilam; execução não iniciou
GREEN: build da solução passou; execução do teste não conectou ao testhost
Review: revisão do diff pendente

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | endpoint protegido sem identidade retorna 401 | teste escrito; execução pendente |
| R2 | policies aplicadas na API | build passou; teste não executado |
| R3 | testes por departamento e perfil via chamadas HTTP | teste escrito; execução pendente |
| R4 | navegação condiz com a API sem controlar acesso | interface exibe apenas a sessão; revisão pendente |

### T3 - Exceção master global

Policies de vendas, gerência e administração agora aceitam a claim `global_master=true` de uma sessão autenticada; claims de departamento/perfil continuam definindo o acesso das contas comuns. A autenticação valida assinatura e origem do JWT, e a claim é emitida do valor persistido.

Verificação: testes cobrem acesso master nas três policies, preservação das respostas de perfis comuns, anônimo negado, e acesso a endpoints sales e admin. Suíte completa passou em Release: 35/35; build Release: 0 avisos/erros.
