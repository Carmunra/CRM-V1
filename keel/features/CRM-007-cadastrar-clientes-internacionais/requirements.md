# CRM-007 - Cadastrar clientes internacionais e contatos

Fonte: `keel/backlog.md`, CRM-007; `docs/MVP Comercial - Escopo e Fluxo.md`, "Fluxo mínimo de ponta a ponta", "Dados mínimos propostos por etapa" e "Regras observáveis para o primeiro uso"; `keel/features/CRM-001-mapear-processo-atual/requirements.md`, "Mapa de dados e responsáveis" e regras R1-R3; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md`, seção 3, Bloco C; `docs/PRD Corporativo - CRM Renaissance.md`, seções 2 e 4.1. Nível: with-design.
Status: rascunho para confirmação; nenhuma implementação autorizada até aprovação explícita.

## História original

> Cadastrar clientes internacionais e contatos. Cliente fica associado ao responsável e pode ser recuperado para uma oportunidade.

## Objetivo

Permitir que o Comercial registre e consulte empresas prospectadas, com dados de contato, classificação, estado do relacionamento e responsável interno. O cadastro pode existir sem oportunidade e deve ser selecionável ao criar uma oportunidade. [fonte: backlog, CRM-007; `docs/MVP Comercial - Escopo e Fluxo.md`, "Fluxo mínimo de ponta a ponta"]

## Fora do escopo

- Importação de planilhas legadas: o processo documentado em `CRM-001` registra que não há planilha operacional legada.
- Cadastro de oportunidade e Kanban, cobertos por CRM-008 e CRM-009.
- Propostas, pedidos/Invoices, cobrança e conversão financeira.
- Sincronização automática com redes sociais, validação externa de Tax ID ou enriquecimento automático de leads.
- Múltiplos contatos por empresa: esta história armazena um contato principal; contatos adicionais ficam para uma história futura.

## Regras e critérios de aceite

R1. Um usuário autorizado do departamento VENDAS ou a conta inicial master global pode criar um cadastro com nome da empresa, telefone, e-mail, nome do contato responsável, Instagram, site, tipo de fornecedor e quantidade atual de seguidores do Instagram. Os campos dessa lista são obrigatórios, conforme `CRM-001`, "Mapa de dados e responsáveis" e AC-1.1. [fonte: decisão do usuário registrada em `CRM-001`; esclarecimento do usuário, 2026-11-27]

R2. O tipo de fornecedor é independente do status do relacionamento e aceita somente Clínica, Farmácia, Wholesaler, Distribuidor ou Revendedor. O status inicial é Lead; a alteração para Cliente é manual após confirmação do primeiro pedido, sem apagar o histórico. [fonte: `CRM-001`, mapa de dados e regras R1-R2]

R3. O registro tem identificador estável e responsável comercial interno. Qualquer usuário do departamento VENDAS pode consultar e editar os cadastros da carteira compartilhada; a conta inicial master global também pode consultar e editar esses cadastros. As permissões das demais contas permanecem inalteradas. [fonte: `CRM-001`, mapa de dados e regra R3; esclarecimento do usuário, 2026-11-27]

R4. País, identificação fiscal e endereços podem ser registrados quando conhecidos, mas são opcionais nesta história e não bloqueiam o cadastro. Não há validação externa de Tax ID nem formato ISO obrigatório para país. [fonte: `docs/MVP Comercial - Escopo e Fluxo.md`, "Dados mínimos propostos por etapa"; confirmação do usuário em 2026-11-27]

R5. Um cliente pode existir sem oportunidade e pode ser associado a mais de uma oportunidade; oportunidades não podem apontar para cliente inexistente. [fonte: `docs/MVP Comercial - Escopo e Fluxo.md`, "Fluxo mínimo de ponta a ponta" e regras observáveis]

R6. A API aplica autenticação e policy no servidor. Usuário anônimo não consulta ou altera clientes; a carteira comercial segue compartilhada entre usuários VENDAS, e o master global tem acesso conforme CRM-006. A interface não substitui a autorização da API. [fonte: CRM-006, R1-R5; PRD, seção 2]

- AC-1.1 GIVEN usuário VENDAS autorizado WHEN envia os campos obrigatórios válidos THEN o cliente é persistido e pode ser recuperado após reinício da API.
- AC-1.2 GIVEN falta de qualquer campo obrigatório ou seguidores negativos/não numéricos WHEN envia o cadastro THEN a API rejeita sem persistir parcialmente.
- AC-1.3 GIVEN novo cliente WHEN é salvo THEN recebe status Lead e um tipo de fornecedor permitido, mantidos separados.
- AC-1.4 GIVEN usuário anônimo WHEN consulta ou altera a API de clientes THEN recebe 401; perfil autenticado sem policy recebe 403.
- AC-1.5 GIVEN cadastro existente WHEN usuário autorizado altera seus dados THEN identificador, status e histórico associado permanecem íntegros.
- AC-1.6 GIVEN cliente cadastrado sem oportunidade WHEN a equipe consulta o diretório THEN o cliente aparece e pode ser escolhido na história CRM-008.
- AC-1.7 GIVEN a conta inicial master global autenticada WHEN abre o diretório THEN pode listar, criar, consultar e editar clientes; GIVEN uma conta ADM sem marca master ou outra conta sem policy WHEN acessa o diretório THEN mantém o comportamento de acesso definido em CRM-006.

## Obrigações explícitas

- Casos de borda: nome/e-mail/telefone vazios; e-mail com espaços e diferenças de caixa; seguidores zero, negativos ou acima do intervalo suportado; Instagram/site em formato inválido; tipo não permitido; responsável inativo ou inexistente; envio anônimo; país, Tax ID ou endereço ausentes.
- Invariantes: status Lead/Cliente não se confunde com tipo de fornecedor; usuário VENDAS não escolhe um ID de cliente inexistente; dados históricos e propostas futuras não são apagados por edição do cadastro.
- Comportamento existente que não muda: `/api/health` e `/api/ready` continuam públicos; `/api/auth/*` e gestão de usuários mantêm as policies já aprovadas.
- Erros e respostas: validação retorna erro claro sem ecoar credenciais; não revelar dados de cliente a chamadas não autorizadas.

## Decisões confirmadas

- Um contato principal por cadastro; múltiplos contatos ficam para história futura.
- Qualquer usuário VENDAS pode consultar e editar cadastros da carteira compartilhada; permissões de edição cruzada de propostas continuam conforme CRM-001/006.
- País, Tax ID e endereços são opcionais e sem validação externa ou código de país obrigatório nesta história.
- Seguidores é inteiro não negativo; a API registra automaticamente a data/hora quando o valor é atualizado.
- Lead passa a Cliente manualmente após confirmação do primeiro pedido, preservando o histórico.
- As decisões acima foram confirmadas pelo usuário em 2026-11-27 ao aprovar os documentos e escolher edição compartilhada pelo Comercial.

## Conflitos entre fontes

- O DER, seção 3, Bloco C, prevê razão social, nome fantasia, Tax ID, país, endereços, contato e responsável, mas não contém Instagram, site, tipo de fornecedor ou seguidores. `CRM-001` acrescenta esses campos obrigatórios por decisão do usuário. O design propõe preservar os campos do DER compatíveis e acrescentar os campos comerciais confirmados.
- O DER descreve um contato principal singular; o modelo aprovado mantém um contato principal por cliente neste MVP.
- O PRD descreve leads e oportunidades; o MVP separa estado Lead/Cliente, etapa do Kanban e dados do cliente. Esta história persiste apenas os dados do cadastro e o status de relacionamento; oportunidade/etapa ficam em CRM-008/009.

## Alterações após confirmação

- 2026-11-27: usuário aprovou os documentos, escolheu edição para todo VENDAS e confirmou os padrões propostos para contato principal, campos internacionais opcionais, schema e conversão Lead/Cliente.
