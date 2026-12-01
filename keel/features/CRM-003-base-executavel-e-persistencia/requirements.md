# CRM-003/004 — Base executável, persistência e migrações

Fonte: `keel/backlog.md` (CRM-003 e CRM-004); `docs/MVP Comercial - Escopo e Fluxo.md`, “Ordem curta de entrega” (base mínima); `docs/STACK Tecnologico - CRM Renaissance.md`, seções 1, 2.2 e 3.1; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md`, seções 1 e 3, Bloco A. Nível: with-design.
Status: aprovado; registro de aprovação mantido em `state.json` pelo Codex após confirmação em conversa.

## História original

> Criar a base técnica do MVP, cobrindo CRM-003 e CRM-004. Preparar a aplicação executável localmente, persistência inicial, migrações reproduzíveis, comandos reais de execução e teste.

## Objetivo

Entregar a base local que permitirá evoluir o MVP Comercial: API e interface inicial executáveis junto com PostgreSQL, esquema inicial versionado em migrações e fundação para auditoria. O escopo desta história é infraestrutura de aplicação e persistência; não inclui cadastro funcional de clientes, Kanban, propostas nem autenticação de usuários.

## Fora do escopo

- Next.js completo, módulos comerciais, telas de negócio, login/RBAC e gestão de usuários.
- Serviço Python, Redis/RabbitMQ, object storage, CI/CD, deploy e ambientes compartilhados.
- Dados de produção, credenciais reais, dados bancários ou seed de usuário administrador.
- Escolha entre instalação separada e multiempresa; manter Renaissance como configuração local provisória sem criar isolamento multiempresa.

## Regras e critérios de aceite

R1. A aplicação deve iniciar localmente com um comando documentado para o PostgreSQL e outro para a aplicação; a interface inicial e a API devem estar acessíveis no ambiente local. [fonte: `keel/backlog.md`, CRM-003; `docs/MVP Comercial - Escopo e Fluxo.md`, “Ordem curta de entrega”]

R2. A API deve distinguir disponibilidade do processo de prontidão do banco; o indicador de prontidão só responde sucesso quando consegue conectar ao PostgreSQL configurado. [fonte: critério CRM-003 no backlog; detalhe observável proposto para operação local]

R3. Uma migração versionada deve criar o esquema inicial em banco PostgreSQL vazio e pode ser reaplicada em ambiente limpo com resultado equivalente, sem edição manual do banco. [fonte: `keel/backlog.md`, CRM-004]

R4. O esquema inicial deve representar somente as entidades do Bloco A necessárias nesta base: `usuarios`, `configuracoes_empresa` e `logs_auditoria`, com UUIDs, unicidade de e-mail, vínculo de auditoria ao usuário quando informado e horário de criação. Nenhum usuário ou dado real será semeado. [fonte: DER, seção 3, Bloco A; o vínculo opcional é premissa técnica, pois o DER não define nulabilidade]

R5. Registros de auditoria são append-only no acesso da aplicação: a infraestrutura de escrita permite inserir eventos com autor, entidade, ação, dados anterior/novo e horário, sem operação de atualização ou exclusão exposta por esse acesso. A aplicação ainda não gera eventos de negócio nesta história. [fonte: DER, Bloco A; backlog CRM-004; limite de escopo]

- AC-1.1 GIVEN Docker Compose e .NET SDK instalados WHEN sigo o README THEN PostgreSQL e aplicação iniciam localmente e a página inicial/API respondem.
- AC-1.2 GIVEN o banco desligado ou indisponível WHEN consulto a prontidão THEN a API não informa que o banco está pronto.
- AC-1.3 GIVEN um PostgreSQL vazio WHEN aplico as migrações documentadas THEN as três tabelas do Bloco A e suas chaves/índices são criadas.
- AC-1.4 GIVEN um banco vazio recriado WHEN executo novamente o procedimento documentado THEN obtenho o mesmo esquema sem passos manuais.
- AC-1.5 GIVEN a camada de auditoria WHEN registro um evento THEN o evento persiste com autor/ação/horário e não há método de atualização ou remoção no repositório da aplicação.

## Obrigações explícitas

- Casos de borda: indisponibilidade do Postgres; banco vazio; migração já aplicada; configuração de conexão ausente/inválida.
- Invariantes: chaves estrangeiras e unicidade de e-mail são impostas pelo banco; nenhum segredo real vai para o repositório.
- Comportamento existente que não muda: preservar a tela estática inicial, a rota `/api/health` e o uso local via Docker Compose enquanto forem compatíveis.
- Erros e respostas: endpoints de prontidão retornam falha não-2xx enquanto banco não estiver acessível; não expor senha/connection string em respostas ou logs.

## Decisões confirmadas

- Decisão registrada em 2026-11-26: continuar com a aplicação ASP.NET Core existente em .NET 10, interface estática e API; usar PostgreSQL 16 via Compose e EF Core/Npgsql nesta fatia.
- `logs_auditoria.usuario_id` será nullable até CRM-005 introduzir identidade autenticada.
- Esta história cria a estrutura append-only; eventos reais de negócio serão integrados em histórias posteriores.

## Conflitos entre fontes

- `docs/STACK Tecnologico - CRM Renaissance.md`, seções 1, 2.1 e 2.2, propõe Next.js e .NET 8. O repositório atual já contém uma API ASP.NET Core `net10.0` servindo `wwwroot` e um Compose PostgreSQL 16. O design propõe aproveitar a base existente; a escolha precisa ser confirmada porque altera framework e estrutura de projeto.
- O documento de stack propõe schemas PostgreSQL por domínio, mas o recorte inicial só usa o Bloco A e não há decisão de tenancy. O design propõe manter as tabelas iniciais em schema dedicado `core`; validar se isso deve ser reduzido para `public` para facilitar o início.

## Alteraçōes após confirmação

- Requisitos, design e tarefas foram aprovados em conversa em 2026-11-26; registro mantido pelo Codex. Decisões de arquitetura aplicadas conforme recomendações descritas nos documentos.

