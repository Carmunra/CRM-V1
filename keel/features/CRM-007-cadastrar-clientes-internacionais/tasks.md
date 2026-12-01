# Tarefas - CRM-007

Requisitos: `requirements.md` · Design: `design.md`
Status: requisitos, design e tarefas aprovados pelo usuário em 2026-11-27.

## T1 - Persistir cliente e migração

Covers: R1-R5
Files: `src/Renaissance.Api/Data/`, `src/Renaissance.Api/Migrations/`, `src/Renaissance.Api.Tests/`
Test first: testar categoria/status válidos, campos e valores numéricos, FK de responsável e mapeamento EF. Teste de integração deve aplicar migration em PostgreSQL vazio e verificar tabela, índices e constraints.
Verification: `dotnet test Renaissance.Crm.sln`; `dotnet ef database update --project src/Renaissance.Api/Renaissance.Api.csproj --startup-project src/Renaissance.Api/Renaissance.Api.csproj`; consultar schema com `psql` ou `dotnet ef migrations list`.
Done when: cliente persiste em schema aprovado, usuário responsável existe, regras de tipo/status são impostas pela API e constraints críticas pelo PostgreSQL.
Depends on: aprovações de requirements, design e tasks registradas no estado Keel.

## T2 - Implementar serviço, API e auditoria

Covers: R1-R6 / AC-1.1 a AC-1.6
Files: `src/Renaissance.Api/Clients/`, `src/Renaissance.Api/Auth/`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api.Tests/`
Test first: testes HTTP para GET/POST/PUT anônimo (401), perfil sem policy (403), VENDAS permitido, payload inválido, cliente inexistente e transição Lead → Cliente. Validar evento de auditoria com estado anterior/novo.
Verification: `dotnet test Renaissance.Crm.sln`.
Done when: CRUD e status usam serviços; autorização é aplicada no servidor; não há escrita parcial nem alteração sem auditoria.
Depends on: T1.

## T3 - Criar diretório e formulário de cliente

Covers: AC-1.1 a AC-1.6
Files: `src/Renaissance.Api/wwwroot/`, `README.md`, `src/Renaissance.Api.Tests/`
Test first: verificação automatizada do fluxo da API/UI autenticada; smoke test cria e consulta cadastro com payload válido; verificar estado sem login e mensagens de validação.
Verification: `dotnet build Renaissance.Crm.sln`; `dotnet test Renaissance.Crm.sln`; iniciar API e demonstrar criação/consulta com cliente de teste.
Done when: usuário VENDAS ou master global consegue entrar, criar, encontrar e editar o cadastro permitido; diretório funciona após recarregar; README registra somente comandos e resultados executados.
Depends on: T2.

## T4 - Exibir o diretório para a conta master global

Covers: R1, R3, R6 / AC-1.7
Files: `src/Renaissance.Api/wwwroot/`, `src/Renaissance.Api.Tests/`
Test first: testar que VENDAS e master recebem a interface e executam o CRUD permitido; contas comuns sem policy continuam vendo a mensagem de acesso e a API as rejeita.
Verification: `dotnet build Renaissance.Crm.sln --no-restore -m:1`; `dotnet test Renaissance.Crm.sln --no-restore -m:1`; smoke test local autenticado com a conta master e recarga da página.
Done when: a conta inicial master usa o diretório atual; nenhuma permissão de outra conta muda; módulos não implementados continuam ausentes.
Depends on: CRM-005 T4 e CRM-006 T3.

## Progresso e evidências

Fluxo documental: `node --test keel/tests/*.test.mjs` passou (1 teste). Isso verifica as aprovações do Keel; não substitui os testes da aplicação. No terminal local do usuário, `dotnet test Renaissance.Crm.sln --no-restore -m:1` executou 30 casos: primeiro 14 passaram/16 falharam; depois 23 passaram/7 falharam. Falhas visíveis: os testes de prontidão executavam `IResult` sem serviços HTTP; o middleware não validava CSRF no login anônimo; e tokens de login usados em POSTs autenticados foram emitidos para principal anônimo. Os testes de prontidão agora inspecionam o resultado tipado; a validação de CSRF do login foi movida para fora do bloco autenticado e o login associa o principal autenticado antes de emitir o token. Build passou após essas correções; nova execução local pendente.

### T1

Status: implementação parcial; bloqueada para aceite de banco.
RED/GREEN: o teste de constraints foi corrigido para consultar `IDesignTimeModel`; a execução local subsequente não mostrou falha de persistência no trecho apresentado. Aplicação da migration em PostgreSQL continua pendente.
Implementado: entidades e mapeamento EF em `comercial.clientes`; migration `AddClients`; FK restritiva, índices e checks para tipo/status/seguidores.
Verificações executadas: `dotnet build Renaissance.Crm.sln --no-restore -m:1` passou (0 avisos/erros); `dotnet ef migrations script` gerou SQL com schema, tabela, FK e checks esperados.
Pendente: aplicar migration e verificar tabela/índices/constraints em PostgreSQL vazio. Docker Desktop respondeu “Acesso negado” ao pipe `dockerDesktopLinuxEngine` e também ao pipe `docker_engine` neste ambiente executor.
Review: revisão de código realizada; validação real do PostgreSQL pendente.

### T2

Status: implementação realizada; verificação HTTP pendente.
RED/GREEN: a execução local mostrou 23 sucessos e 7 falhas no total; os erros de POST mostravam `Invalid CSRF token`. O middleware e a emissão do token foram corrigidos; confirmação por nova execução local pendente.
Implementado: serviço e rotas GET/POST/PUT sob policy `sales`; validação de campos/tipo/status/responsável; edição compartilhada; escrita de cliente e auditoria no mesmo `SaveChanges`; snapshot anterior/novo e conversão Lead → Customer sem regressão.
Verificações executadas: compilação completa da solução passou; testes HTTP não foram executados até os asserts.
Review: revisão de código realizada; execução automatizada pendente.

### T3

Status: interface implementada; smoke test autenticado pendente.
RED/GREEN: a captura local mostrou 7 falhas no total antes das correções; a compilação passou após ajustar a emissão/validação do token CSRF. Smoke test por nova execução local pendente.
Implementado: diretório compartilhado com busca, formulário de criação/edição, conversão manual de status, campos opcionais e mensagens de acesso; a API continua sendo a fonte de autorização.
Verificações executadas: `dotnet build Renaissance.Crm.sln --no-restore -m:1` passou; `node --check` do JavaScript embutido passou.
Pendente: smoke test end-to-end com PostgreSQL e usuário VENDAS; não há evidência de criação/consulta após reinício da API neste ambiente.
Review: revisão de código realizada; smoke test pendente.

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1-R3 | modelo e migration gerada; testes HTTP tentados | build e SQL gerado; testes não iniciaram por falha de conexão do `testhost` |
| R4 | validação de opcionais, e-mail, URL, seguidores e tipo | implementação compilada; testes HTTP pendentes |
| R5 | FK restritiva e cadastro sem oportunidade | FK consta no SQL gerado; aplicação no PostgreSQL pendente |
| R6 | policy VENDAS, 401/403 e auditoria | implementação compilada; testes HTTP pendentes |

### T4 - Diretório para master global

A tela agora permite acesso ao diretório para usuário VENDAS ou master global, identifica a sessão master na barra superior e, para o master, carrega seletor de vendedor responsável entre usuários ativos de VENDAS. A API permite a operação do master persistido e continua exigindo um responsável ativo de VENDAS. Para contas comuns, as regras existentes permanecem.

Verificação: testes cobrem a condição master/VENDAS na página, criação master atribuída a vendedor ativo e acesso negado para ADM comum. Migration local `AddGlobalMaster` aplicada; execução posterior confirmou banco atualizado. Suíte completa Release passou 36/36; build Release passou com 0 avisos/erros; JavaScript embutido passou em `node --check`. Captura visual confirmou sessão MASTER GLOBAL e diretório visível; smoke test de criação no navegador após a correção do seletor ainda não executado.

## Atualização de evidências — 2026-11-27

O usuário confirmou a execução local final de `dotnet test Renaissance.Crm.sln --no-restore -m:1 --logger "console;verbosity=normal"`: 30 testes aprovados, 0 falhas. Após a correção do helper de cookies/CSRF, `dotnet build Renaissance.Crm.sln --no-restore -m:1` também passou com 0 avisos e 0 erros.

T2: testes automatizados de API, autenticação, autorização, auditoria e clientes aprovados (30/30 no conjunto). T3: teste da página/diretório e operações de API incluídos no conjunto aprovado; smoke test manual de ponta a ponta no navegador ainda pendente.

T1 continua bloqueada para aceite completo: a migration foi gerada e o SQL revisado, mas ainda falta aplicá-la e inspecionar o schema em PostgreSQL vazio. A verificação depende de iniciar o serviço Docker Compose com `CRM_POSTGRES_DB`, `CRM_POSTGRES_USER` e `CRM_POSTGRES_PASSWORD` definidos. O build/test executados no ambiente do Codex não substituem essa validação de integração.

Convergência revisada: R1-R4 e R6 têm cobertura automatizada aprovada; R5 permanece pendente de aplicação/inspeção da migration. A história não deve ser marcada como totalmente concluída até essa validação e o smoke test final.

## Atualização de validação PostgreSQL — 2026-11-27

No terminal PowerShell do usuário, `dotnet ef database update --project src\Renaissance.Api\Renaissance.Api.csproj --startup-project src\Renaissance.Api\Renaissance.Api.csproj` terminou com `Done.` Foram confirmadas no PostgreSQL a tabela `comercial.clientes`, a FK `FK_clientes_usuarios_vendedor_responsavel_id`, a PK e as checks `ck_clientes_seguidores_instagram_nonnegative`, `ck_clientes_status` e `ck_clientes_tipo_fornecedor`. O histórico de migrations lista `InitialCore`, `AddUserProfile` e `AddClients`.

T1: concluída e validada no banco real. T2: 30/30 testes aprovados. T3: interface e rotas cobertas por testes automatizados; resta o smoke test manual no navegador com um usuário VENDAS e confirmação após recarga. A aplicação requer inicialização da conta administrativa antes do uso interativo.
