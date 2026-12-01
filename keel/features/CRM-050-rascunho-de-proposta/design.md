# Design — CRM-050

Requirements: requirements.md · Status: approved by Jonathan Dantas on 2026-11-29

<!-- frozen after approval: start -->
Trigger: data/migration — cadastro de produtos e persistência de propostas e itens; contract — operações de consulta e gravação na API Comercial.

## Approach

O módulo Vendas/Comercial entrega catálogo e rascunhos na aplicação .NET atual. A proposta é vinculada à oportunidade e mantém valores próprios por item. O servidor verifica permissões, recalcula valores e grava o rascunho em uma única transação. O fluxo usa os dados do Comercial e funciona sem Logística ou RH. [R1, R2, R3, R4, R5, R6, R7; `keel/product.md`, “Direção técnica proposta”]

## Code map

| Path | What changes | Reuse / do not touch |
|---|---|---|
| `src/Renaissance.Api/Data/CrmDbContext.cs:11` e `Migrations/` | Mapear catálogo, propostas e itens no schema `comercial` e criar migration aditiva. | Reusar cliente, oportunidade e usuário como referências; manter tabelas existentes. |
| `src/Renaissance.Api/Catalog/` e `src/Renaissance.Api/Proposals/` | Contratos tipados, rotas e serviços para catálogo e propostas. | Seguir a separação entre rotas e regras de `src/Renaissance.Api/Opportunities/OpportunityEndpoints.cs:12` e `OpportunityService.cs:47`. |
| `src/Renaissance.Api/Program.cs:138` e `Auth/AuthorizationPolicies.cs:9` | Registrar serviços e rotas; aplicar policies e verificação de titularidade no servidor. | Reusar autenticação, CSRF, usuário ativo e a exceção da conta master global de CRM-006 R5. |
| `src/Renaissance.Api/wwwroot/index.html:542` | Abrir o editor e a lista de propostas a partir do detalhe da oportunidade. Disponibilizar gestão do catálogo para os perfis autorizados. | Reusar a navegação e os padrões atuais de formulário e feedback. |
| `src/Renaissance.Api.Tests/ClientApiTests.cs` e `OpportunityPersistenceTests.cs` | Acrescentar testes de API e persistência da proposta e do catálogo. | Reusar o padrão `TestServer` e complementar as verificações relacionais com PostgreSQL quando disponível. |

## Contracts and data

- Catálogo comercial: identificador, nome/descritivo, preço de referência e preço mínimo em USD. Proposta: identificador próprio, oportunidade, vendedor responsável capturado na criação, moeda USD, indicação de aprovação pendente, datas e revisão para concorrência. O cliente vem da oportunidade no servidor, sem duplicar a associação. Várias propostas podem coexistir na mesma oportunidade. [R1, R3, R5, R7; DER §3, Blocos B e C; CRM-001, R5]
- Item: identificador, proposta, referência opcional ao produto, descrição conservada no rascunho, quantidade inteira positiva, preço unitário efetivamente cotado e, para catálogo, piso avaliado na gravação. O servidor resolve o produto e seu piso a partir do catálogo. Alterar o catálogo por si só preserva os valores das propostas salvas. [R2, R3, R6, R7]
- Na gravação, validar todos os itens antes de alterar o banco. Calcular quantidade × preço em cada linha e somar com `decimal`; a API devolve subtotal e total calculados, sem receber esses valores como entrada. Usar campos PostgreSQL `numeric` com duas casas para preços e rejeitar precisão ou valores fora da faixa antes da gravação. Sem coluna duplicada de total: a leitura calcula a partir dos itens persistidos. [R4, R6]
- Catálogo em `/api/catalog/products` com consulta Comercial e criação/edição gerencial. Propostas em `/api/opportunities/{id}/proposals` para criar/listar e `/api/proposals/{id}` para consultar/editar. A edição envia a revisão lida pelo usuário e a lista completa de itens; se a revisão divergir, retornar `409` para evitar sobrescrita. IDs de item enviados para edição devem pertencer à proposta. Retornar `400` para dados inválidos, `403` para edição sem permissão e `404` para registros inexistentes. [R1, R2, R5, R6, R7]
- Produto abaixo do piso marca a proposta como pendente. Em cada gravação, recalcular esse estado a partir do conjunto de itens enviado e dos respectivos pisos; item livre segue a regra de preço válido. A decisão gerencial e o bloqueio de emissão entram no Chat 7. [R2, R3; `requirements.md`, “Out of scope”]

## New structure and rationale

| Element | Kind | Rationale | Simpler alternative and why not |
|---|---|---|---|
| Proposals | module | R1, R2, R3, R4, R5, R6; rascunhos têm dados e regras próprios. | Colocar regras no serviço de Oportunidades misturaria operações com dados e permissões distintos. |
| Proposal DTOs | mapper/DTO | R1, R2, R3, R4, R5, R6; entradas aceitam apenas campos editáveis. | Receber entidades EF aceitaria campos de controle do servidor, como titularidade e estado de aprovação. |
| Catalog | module | R7; catálogo tem escrita gerencial independente da edição de proposta. | Colocar escrita de catálogo no serviço de Propostas misturaria operações com permissões distintas. |
| Catalog DTOs | mapper/DTO | R7; a API expõe somente os campos do catálogo comercial. | Receber entidades EF vincularia o contrato diretamente ao armazenamento. |

## Alternatives considered

O DER §3, Blocos B e C, usa itens do catálogo na Invoice. A CRM-050 propõe catálogo de preços e proposta próprios dentro do Comercial, conforme `keel/product.md`, “Direção técnica proposta”, e CRM-001, “Objetivo” e R4–R6. Isso permite cotar itens livres e mantém a responsabilidade pelo cálculo no Comercial. Nenhuma biblioteca nova é necessária.

## Cross-cutting concerns

- Security: leitura pela policy Comercial; gestão do catálogo pela policy Gerente Comercial e edição de proposta por titular ou gerente. Reusar a exceção master global já definida em CRM-006 R5; usuários ADM comuns não ganham permissão gerencial nessas rotas.
- Privacy: limitar a resposta comercial aos dados necessários de catálogo, oportunidade, cliente e responsável. Manter valores das propostas fora de logs de requisição.
- Performance: consultar propostas por oportunidade e itens por proposta com índices; carregar catálogo selecionado e itens necessários sem uma consulta SQL por linha.
- Observability: registrar horários de criação e atualização e cobrir recusas de autorização e conflito em testes.
- Migration/rollback: adicionar as três tabelas comerciais e seus vínculos; validar geração do SQL e aplicação em base vazia quando disponível. Reverter a aplicação preserva as tabelas; remover a migration em banco com dados exige backup das propostas e do catálogo.

## Risks and pattern breaks

- Duas gravações do mesmo rascunho podem se sobrepor. Usar revisão otimista e gravar cabeçalho e itens numa única transação; após conflito, a interface pede recarga.
- O preço mínimo pode mudar entre consulta e gravação. Ler o piso no servidor e preservar no rascunho o piso avaliado, junto do preço cotado.

## ADR candidate?

No — o desenho detalha esta funcionalidade dentro da fronteira Comercial já registrada em `keel/product.md` e segue o padrão existente de .NET, EF e PostgreSQL.
<!-- frozen after approval: end -->
