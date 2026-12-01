# MVP comercial da Renaissance — roteiro por história

Use cada seção como instrução inicial de um chat ou como descrição de uma história no Jira. Inclua as regras comuns em cada novo chat. Os IDs indicam referências ao backlog. Quando uma etapa reunir várias histórias, consulte o estado de cada uma. As saídas abaixo são critérios para verificar ao final do trabalho.

## Regras para todos os chats

- Trabalhe na mesma pasta do projeto. Siga o [AGENTS.md](../AGENTS.md) e leia [keel/product.md](../keel/product.md) antes de trabalhar em uma história.
- No início e antes de escrever código, execute `node keel/bin/flow.mjs status keel/features/<ID>-<slug>` para a história em questão. Retome a partir do estado dos arquivos e das evidências existentes.
- Ao transformar uma regra em requisito, cite o arquivo e a seção de origem. Registre dúvidas e resolva comigo as que impedem a implementação.
- Apresente requisitos e tarefas para minha revisão conforme o fluxo do projeto. Inclua design quando houver mudança de contrato, dados, dependência ou segurança. Aguarde as aprovações exigidas e deixe que eu mesmo as registre. Nunca registre aprovação em meu nome.
- Implemente uma tarefa por vez e registre os comandos executados e os resultados observados. Para teste ou build sem comando disponível, registre `não disponível`.
- Antes de **cada commit**, mostre o diff exato que pretende incluir e peça minha autorização explícita. Se o conteúdo mudar, apresente o novo diff.

## Chat 1 — Fechar escopo e mapear a planilha

Consulte o [escopo do MVP](MVP%20Comercial%20-%20Escopo%20e%20Fluxo.md), o [backlog](../keel/backlog.md) e a [história CRM-001](../keel/features/CRM-001-mapear-processo-atual/requirements.md). Compare a planilha operacional com os fluxos de cliente, oportunidade e proposta. Para cada campo, registre a aba e a coluna de origem, o responsável pelo preenchimento, o destino no CRM e as dúvidas. Se faltar a planilha, solicite a cópia usada pela equipe e identifique o que depende dela.

Apresente as decisões que impedem a implementação e prepare requisitos curtos com base nas respostas. Esta etapa termina na definição do escopo, sem escrita de código.

**Saída esperada** — Matriz da planilha e escopo do MVP confirmado por mim.

## Chat 2 — Aplicação executável e banco de dados

Para CRM-003 e CRM-004, confira o que já executa no repositório. Consulte o escopo aprovado e as seções pertinentes da [stack](STACK%20Tecnologico%20-%20CRM%20Renaissance.md) e do [DER](DER%20-%20Arquitetura%20e%20Modelagem%20de%20Dados%20-%20CRM%20Renaissance.md). Apresente as decisões de arquitetura e as tarefas. Após as aprovações, complete a aplicação local, a persistência inicial e as migrações reproduzíveis.

**Saída esperada** — Aplicação e banco iniciam localmente. Registre como preparar um banco vazio, aplicar as migrações, iniciar a aplicação e executar os testes disponíveis.

## Chat 3 — Login e permissões

Para CRM-005 e CRM-006, compare o código atual com as regras de acesso do [PRD](PRD%20Corporativo%20-%20CRM%20Renaissance.md). Prepare requisitos, design de segurança e tarefas para revisão. Implemente login e autorização no servidor para os perfis comerciais e administrativos definidos para a primeira versão.

**Saída esperada** — Demonstre uma ação permitida e outra negada conforme as permissões de cada perfil. Teste a negativa por requisição direta ao servidor, inclusive quando a opção estiver oculta no menu.

## Chat 4 — Cadastro de clientes

Para CRM-007, use a matriz aprovada no Chat 1 e as seções relevantes do PRD e do DER. Submeta os requisitos e as tarefas à revisão. Implemente cadastro, edição e consulta de clientes e contatos, com responsável comercial.

**Saída esperada** — Cadastre um cliente, edite seus dados e localize-o novamente com seus contatos e responsável, pronto para ser selecionado em uma oportunidade.

## Chat 5 — Oportunidades e Kanban

Para CRM-008 a CRM-012, consulte os requisitos aprovados, o código atual, o PRD e a [arquitetura de telas](Arquitetura%20de%20Telas%20-%20UX-UI%20-%20CRM%20Renaissance.md). Entregue o fluxo em tarefas pequenas. Crie uma oportunidade vinculada ao cliente e exiba o card em **Prospecção**. Implemente a movimentação entre etapas, o registro de contatos no histórico, a pausa com follow-up e o encerramento com motivo.

**Saída esperada** — Funil comercial utilizável com histórico. Teste no servidor as transições permitidas e negadas e demonstre que a etapa e os registros persistem após recarregar.

### Verificação do Chat 5 em 2026-11-29

- CRM-008 a CRM-012 implementadas. Build da solução com 0 erros. O aviso NU1900 indica que a auditoria de pacotes não conseguiu consultar o NuGet.
- Execução direta de 21 testes existentes de API e persistência, com `TestServer` e EF Core InMemory. Os 21 passaram. Os testes consultaram novamente a API após criar, mover, pausar, retomar e encerrar a oportunidade e após registrar contatos. Também cobriram autorização, transição inválida, histórico e filtros. O script da página passou em `node --check`.
- EF Core sem mudanças pendentes no modelo. Script idempotente de migrations gerado com `dotnet ef migrations script --idempotent --no-build`.
- Verificação das migrations em PostgreSQL real, concorrência relacional e recarga no navegador não disponíveis nesta execução. O Docker Engine não respondeu e o ambiente recusou conexão TCP em `127.0.0.1`. O VSTest também não concluiu a execução.

## Chat 6 - Itens, preços e rascunho de proposta

Prepare uma história própria para proposta com base nas decisões aprovadas no Chat 1. Consulte os requisitos do MVP, o código relacionado e os trechos pertinentes do DER. Apresente o design de dados e as tarefas para aprovação. Vincule o rascunho à oportunidade, implemente itens e preços no formato acordado e calcule os totais no servidor.

**Saída esperada** — Crie uma proposta, altere um item e confira o total recalculado contra o valor esperado para o exemplo.

## Chat 7 — PDF, versões e acompanhamento

Retome a história aprovada da proposta, o modelo visual escolhido e o código do rascunho. Apresente as tarefas para revisão. Implemente a emissão do PDF com identificador e versão. Preserve o conteúdo de cada emissão e registre o envio manual e o resultado comercial na oportunidade.

**Saída esperada** — PDF pronto para envio e histórico da negociação consultável. Emita uma proposta, gere uma revisão e recupere a versão anterior com seus valores e conteúdo originais.

## Chat 8 — Teste completo e fechamento do MVP

Valide o escopo aprovado com dados de exemplo. Use a sequência abaixo como roteiro da demonstração e checklist de aceite. Marque cada item após verificar o resultado.

- [x] Entrar com um usuário comercial. *(Verificado via `MvpEndToEndTests` com login + cookie HttpOnly + CSRF.)*
- [x] Cadastrar um cliente e criar uma oportunidade vinculada a ele. *(Verificado via `MvpEndToEndTests`: `POST /api/clients` + `POST /api/opportunities` em `Prospecting`.)*
- [x] Mover a oportunidade no Kanban e registrar um contato no histórico. *(Verificado via `MvpEndToEndTests`: transições de etapa + `POST /api/opportunities/{id}/interactions`.)*
- [x] Montar a proposta, conferir os valores e emitir o PDF. *(Verificado via `MvpEndToEndTests` e `ProposalApiTests`: catálogo + item livre + desconto/frete + aprovação gerencial + emissão `v1`/`v2` imutáveis + download `application/pdf` em PT/EN/ES.)*
- [x] Registrar o envio e o resultado comercial na oportunidade. *(Verificado via `MvpEndToEndTests` e `ProposalApiTests`: `/send`, `/outcome`, integração em `/timeline`, avanço até `Won` e conversão `Lead` → `Customer` sem acionar Financeiro/Invoice.)*
- [x] Corrigir as falhas encontradas e repetir os passos afetados. *(Nenhuma falha remanescente na suíte automatizada após a última execução.)*
- [x] Executar os testes e o build disponíveis e registrar os resultados.
- [x] Documentar instalação, backup e limitações observadas. *(Registrado em `README.md`.)*

### Verificação dos Chats 6, 7 e 8 em 2026-12-01

- **Chat 6 (`CRM-050`, T1–T4):** catálogo comercial (`/api/catalog/products`), rascunhos com itens livres e de catálogo em USD, revisão otimista (`409`), proteção de titularidade/gerência e avaliação de preço mínimo (`pendingApproval`) implementados e commitados (`71e56c6`, `01230a0`, `f761258`, `2c2da7d`).
- **Chat 7 (`CRM-051`, T1–T5):** cadastro da empresa emitente (`core.configuracoes_empresa`), desconto fixo/frete/validade/condições/idioma (`PT`/`EN`/`ES`), aprovação gerencial com observação obrigatória e invalidação ao editar, versões sequenciais imutáveis com snapshot e idempotência, geração de PDF 1.4 (`ProposalPdfRenderer`), restyle visual **Renaissance Bio Global** em `index.html`, envio manual e resultado comercial integrados à linha do tempo da oportunidade implementados e commitados (`479793b`, `7bc8900`, `326e5a0`, `ee0fff5`, `ae9bfe2`).
- **Build:** `dotnet build Renaissance.Crm.sln --no-restore -m:1` — **aprovado** (0 erros; 1 aviso `NU1900` por ausência de rede no NuGet).
- **Testes:** `dotnet test Renaissance.Crm.sln --no-restore -m:1` — **aprovado** (**61/61** testes passando, 0 falhas), incluindo o fluxo ponta a ponta `MvpEndToEndTests`.
- **Fluxo documental Keel:** `node --test keel/tests/*.test.mjs` — **aprovado** (1/1).
- **EF Core e JS:** `dotnet ef migrations has-pending-model-changes` (sem pendências), `dotnet ef migrations script --idempotent --no-build` (SQL gerado com êxito) e validação sintática do `<script>` em `src/Renaissance.Api/wwwroot/index.html` (`JS syntax OK`).
- **Verificações não disponíveis nesta execução:** aplicação das migrations em PostgreSQL 16 via Docker e validação manual interativa no navegador (`não disponível`).

**Saída esperada** — Demonstração do fluxo completo, checklist com evidências e eventuais pendências para minha decisão de aceite do MVP.
