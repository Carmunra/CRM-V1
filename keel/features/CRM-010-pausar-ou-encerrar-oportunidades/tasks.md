# Tarefas - CRM-010

Requisitos: `requirements.md` — Design: `design.md`. Status: aprovado para implementação.

## T1 - Pausar com follow-up

Covers: R1, R3-R4 / AC-1.1, AC-1.2. Files: `Data/`, `Opportunities/`, `wwwroot/index.html`, testes.
Test first: campos/data inválidos não mudam estado; pausa válida recuperada em novo GET.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`; build Release; `node --check`.
Done when: follow-up e feedback persistem, pausa aparece no funil e retomada preserva dados/histórico. Depends on CRM-009 e decisões confirmadas.

## T2 - Encerrar com motivo

Covers: R2-R4 / AC-1.3, AC-1.4. Files: `Opportunities/`, `wwwroot/index.html`, testes.
Test first: motivo/feedback vazios rejeitados; encerramento válido persiste e mantém trilha.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`; build da solução.
Done when: motivo e eventos aparecem após reload. Depends on: T1.

## Progresso e convergência

### T1 - Pausar com follow-up

Status: implementação e migration concluídas; aplicação em PostgreSQL pendente.
RED: o teste inicialmente não compilou porque evento ainda não tinha `Action` e `Feedback`; após incluir os campos, o fluxo de pausa/retomada passou.
GREEN: build Release sem erros. Harness in-process passou no mapeamento de colunas/checks e nos testes de API. Data passada retornou 400 e não alterou etapa nem eventos. Data de hoje com feedback pausou a oportunidade; GET por ID em nova requisição retornou `Paused` e follow-up. Retomada explícita restaurou a etapa anterior, preservou follow-up e deixou os dois eventos na trilha. `node --check` e asserções da página para coluna pausada/formulário passaram.
Migration `AddOpportunityPauseAndClosure` inclui colunas `follow_up_date`, `motivo_encerramento`, `feedback` e constraints de encerramento/ações/pausa. Script EF idempotente revisado; `has-pending-model-changes` confirmou snapshot alinhado.
Review: comandos validados no serviço, gravação do estado/evento em `SaveChanges`, eventos append-only. O teste oficial `dotnet test` segue bloqueado por `SocketException 10013` do testhost; harness direto não substitui VSTest. Migration não aplicada a PostgreSQL real.

### T2 - Encerrar com motivo

Status: implementada; migration pendente de aplicação em PostgreSQL.

RED: o teste de fechamento recebeu 405 antes da rota existir.
GREEN: build Release dos projetos API e testes passou. Harness in-process validou fechamento sem motivo/feedback (400, sem estado/evento parcial), fechamento válido (200), nova consulta GET com etapa `Closed` e motivo, repetição do encerramento (400), tentativa de avançar oportunidade encerrada (400) e evento append-only com motivo/feedback.
UI: coluna Encerrado, formulário obrigatório de motivo/feedback e recarga da lista após sucesso. As asserções da página incluem modal e coluna; `node --check` passou.
Review: encerramento terminal e gravação do motivo/evento na mesma operação de persistência. Build Release terminou sem erros; NU1900 indica que a auditoria NuGet não conseguiu acessar nuget.org. O VSTest oficial permanece bloqueado por SocketException 10013 do testhost; o harness direto passou os métodos de API/persistência. PostgreSQL real não foi aplicado/testado.

### Evidência conjunta T1/T2

Harness direto passou criação/GET, autorização, progressão válida até `Won`, rejeição de salto e terminal, pausa com follow-up, retomada para etapa anterior, fechamento com motivo, mapeamentos e imutabilidade do histórico. A cada fluxo, GET/reconsulta confirmou os dados persistidos no provider de teste. `node --check` da página passou. PostgreSQL real e execução via VSTest permanecem pendentes pelas limitações acima.

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1, R3-R4 | rejeição de data passada, pausa + GET, retomada + histórico | passou em harness in-process |
| R2-R4 | fechamento terminal, motivo/feedback, GET e proibição de reabertura | passou em harness in-process |
