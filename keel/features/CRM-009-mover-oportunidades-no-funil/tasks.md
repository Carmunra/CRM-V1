# Tarefas - CRM-009

Requisitos: `requirements.md` — Design: `design.md`. Status: aprovado para implementação.

## T1 - Persistir transições

Covers: R2-R3 / AC-1.1, AC-1.4. Files: `Data/`, `Migrations/`, testes.
Test first: evento/state após novo contexto; update/delete rejeitados.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`; script EF.
Done when: etapa e histórico persistem atomicamente. Depends on: CRM-008 e regra de transição confirmada.

## T2 - API, quadro e reload

Covers: R1-R4 / AC-1.1 a AC-1.3. Files: `Opportunities/`, `wwwroot/index.html`, testes.
Test first: transição autorizada/inválida, 401/403 e GET após mover.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`; `dotnet build Renaissance.Crm.sln --no-restore -m:1`; `node --check` do script da página.
Done when: card muda de coluna e persiste após reload. Depends on: T1.

## Progresso e convergência

### T1 - Persistir transições

Status: modelo e migration concluídos; aplicação no PostgreSQL pendente.
RED: o build falhou como esperado porque `OpportunityStageEvent` e o DbSet ainda não existiam.
GREEN: dois métodos de persistência executados diretamente em harness in-process passaram: mapeamento/FKs restritivas e gravação seguida de leitura em novo `DbContext`, com edição/exclusão rejeitadas. A migration cria somente `comercial.oportunidade_etapas` com etapa anterior/nova, usuário, horário, FKs restritivas e índices. O script EF idempotente foi conferido; após build normal, `dotnet ef migrations has-pending-model-changes` confirmou snapshot alinhado.
Review: histórico bloqueado contra alteração/exclusão no `CrmDbContext`. A migration não foi aplicada a PostgreSQL real. Harness direto não substitui `dotnet test`, bloqueado pelo erro de socket do testhost neste executor.

### T2 - API, quadro e reload

Status: implementação concluída; aplicação da migration e teste relacional de concorrência pendentes.
RED: o teste de transição retornou 405 antes da rota. O teste de concorrência com dois contextos revelou que o provedor InMemory não reproduz conflito relacional.
GREEN: build Release passou sem erros; aviso NU1900 informa apenas que a auditoria de pacotes não alcançou NuGet. `node --check` passou. O harness in-process executou os métodos xUnit de página, autorização, criação, persistência, imutabilidade, token de concorrência e API de transição.
O usuário comercial avançou por Abordagem, Conversa, Proposta Enviada, Negociação e Fechado/Ganho. O servidor rejeitou pulo de etapa e tentativa de sair de Ganho. Um GET autenticado subsequente retornou `Won`; a base em memória registrou cinco eventos, com autor e etapas anterior/nova. `Stage` está configurado como token otimista de concorrência; o provedor InMemory não valida conflito SQL e não há PostgreSQL disponível neste executor.
Review: o estado só muda após `POST`; a UI reconsulta a API e renderiza os cartões com `textContent`. `dotnet test` oficial continua bloqueado por `SocketException 10013` do testhost ao conectar ao loopback. Não foi feita demonstração em navegador real nem aplicada migration em PostgreSQL.

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1-R4 | POSTs adjacentes, rejeição de pulo/terminal, GET de reload e UI de seis colunas | passou em harness in-process |
| AC-1.4 | evento append-only | passou em harness in-process |
| concorrência | token de concorrência no modelo | configuração confirmada; conflito relacional pendente |