# Tarefas - CRM-008

Requisitos: `requirements.md` — Design: `design.md`. Status: aprovado para implementação.

## T1 - Modelo e persistência

Covers: R1-R3 / AC-1.1, AC-1.2. Files: `Data/`, `Migrations/`, testes.
Test first: FK, estágio inicial e leitura com contexto separado.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`; gerar script EF da migration.
Done when: oportunidade vinculada persiste conforme requisitos aprovados. Depends on: definição aprovada de responsável/campos.

## T2 - API e quadro

Covers: R1-R4 / AC-1.1 a AC-1.4. Files: `Opportunities/`, `Program.cs`, `wwwroot/index.html`, testes.
Test first: 401/403, cliente inválido, criação e GET após POST.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`; `dotnet build Renaissance.Crm.sln --no-restore -m:1`; `node --check` do script da página.
Done when: card em Prospecção reaparece após nova consulta autenticada. Depends on: T1.

## Progresso e convergência

### T1 - Modelo e persistência

Status: código e migration concluídos; aplicação da migration em PostgreSQL pendente.
RED: o VSTest oficial não iniciou descoberta; o testhost recebeu `SocketException 10013` ao conectar ao loopback `127.0.0.1`. A primeira execução direta da assertion apontou incompatibilidade de tipo na expectativa do default (enum versus string); expectativa corrigida para o tipo do modelo.
GREEN: build Release da solução passou com 0 avisos/erros. Os dois métodos xUnit de persistência executados diretamente em harness in-process passaram: mapeamento da tabela/FKs/checks e leitura por novo `DbContext`. Migration EF `AddOpportunities` gerada; SQL contém tabela, FKs restritivas, check das etapas e índices. `dotnet ef migrations has-pending-model-changes` confirmou snapshot alinhado.
Review: migration e mapeamento inspecionados. Harness direto não substitui `dotnet test`; PostgreSQL real não foi usado.

### T2 - API e quadro

Status: implementação concluída; demonstração por navegador e PostgreSQL real pendente.
RED: assertion da página falhou antes da UI e requisição autenticada retornou 405 antes de mapear endpoints.
GREEN: build Release da solução passou com 0 avisos/erros. Os métodos xUnit de página, criação + GET após POST e autorização/cliente ausente foram executados diretamente em harness in-process e passaram. O POST cria uma oportunidade em Prospecting; um GET autenticado subsequente, em nova requisição, encontra a mesma oportunidade e cliente. Teste de permissão validou 401 anônimo, 403 para departamento sem acesso e 400 para cliente ausente, sem oportunidade nem auditoria parcial. `node --check` no script inline passou.
Review: regras de autorização e persistência ficam no serviço/API; card é renderizado com `textContent`. `dotnet test` oficial permanece bloqueado pelo erro de socket do testhost; o harness direto não o substitui. Não foi aplicado migration em PostgreSQL real.

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1-R4 | POST autenticado seguido de GET em nova requisição; validação de 401/403/400; build e verificação sintática JS | passou no harness in-process; VSTest oficial bloqueado pelo executor |