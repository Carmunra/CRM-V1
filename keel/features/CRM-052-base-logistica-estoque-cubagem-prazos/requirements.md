# CRM-052 — Base Logística: Perfil, Catálogo/Cubagem, Estoque por Lote e Prazos Padronizados

Fonte: Solicitação do usuário em 2026-12-03 (início da Fase 2 — Logística), `keel/backlog.md` (CRM-014 a CRM-018), `docs/PRD Corporativo - CRM Renaissance.md` (§2, §4.3, §5), `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` (§3 Blocos A e B, §4 regra 2) e `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` (§1 e §2 Tela 4, Aba 3) · Nível: with-design
Status: rascunho

## História original

> Com a parte comercial praticamente pronta, vamos agora partir para a segunda fase que é a logística
>
> Decisões confirmadas pelo usuário em 2026-12-03:
> - Arquitetura: manter no mesmo projeto ASP.NET Core (`Renaissance.Api`) com módulo isolado (`Logistics`) e schema `logistica` no PostgreSQL.
> - Trava financeira (RN-F01): incluir passo enxuto de liberação na etapa de expedição (CRM-054).
> - Primeira fatia: Base Logística — perfil `LOGISTICA`, catálogo com SKU/cubagem, estoque por lote/movimentações auditadas e prazos padrão por país/modal.
> - Regra de estoque (D1): reserva virtual ao criar/liberar Pedido + baixa física definitiva ao iniciar `Em Separação` (estrutura de saldo reservado preparada nesta história; consumo pelo pedido na CRM-054).

## Objetivo

Estabelecer a fundação operacional do **Módulo de Logística** no CRM Renaissance, permitindo criar e autenticar usuários do departamento `LOGISTICA` com isolamento de permissões no servidor, enriquecer o catálogo de produtos com SKU e dados de cubagem/peso, controlar saldos físicos e reservados por lote com trilha de auditoria imutável e manter a matriz de prazos padronizados por país de destino e modal de transporte. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §2 e §4.3; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §3 Bloco B; `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` Tela 4, Aba 3]

## Fora do escopo

- Integração visual/automática de disponibilidade de estoque e cotações de prazo dentro do construtor de propostas (ficará na CRM-053 / CRM-019 e CRM-022).
- Trava financeira enxuta, reserva automática de estoque ao emitir/liberar Pedido, fila de ordens logísticas, separação, expedição com AWB/BL e gestão de ocorrências (ficará na CRM-054 / CRM-026, CRM-028 a CRM-030).
- Geração de PDF do *Packing List* e armazenamento privado de anexos POD/SWIFT (ficará na CRM-055 / CRM-031 e CRM-032).
- Validação sanitária ANVISA / órgãos estrangeiros e módulo Jurídico (CRM-038 e CRM-039).
- Alteração de preços comerciais (`ReferencePrice` e `MinimumPrice`) pelo perfil `LOGISTICA`.

## Regras e critérios de aceite

R1. WHEN um administrador ou Master global gerenciar contas de usuário THE CRM SHALL aceitar a combinação departamento `LOGISTICA` com perfil `LOGISTICA`, aplicar autorização no servidor para endpoints logísticos e bloquear acesso cruzado não autorizado. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §2 e §5; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §1 e §3 Bloco A]

- AC-1.1 GIVEN um administrador autenticado WHEN criar um usuário com departamento `LOGISTICA` e perfil `LOGISTICA` THEN o usuário é persistido, consegue autenticar-se e receber sessão válida.
- AC-1.2 GIVEN um usuário `LOGISTICA` autenticado WHEN tentar acessar diretamente endpoints exclusivos de Vendas ou Administração (`/api/clients`, `/api/opportunities`, `/api/admin/users`) THEN o servidor responde `403 Forbidden`.
- AC-1.3 GIVEN um vendedor `COMERCIAL`, `GERENTE_COMERCIAL` ou `ADMINISTRATIVO` (não-master) WHEN tentar criar ou alterar especificações logísticas, lotes, movimentações de estoque ou prazos padronizados THEN o servidor responde `403 Forbidden`.
- AC-1.4 GIVEN um vendedor `COMERCIAL` autenticado WHEN consultar leitura de estoque consolidado, cálculo de cubagem ou prazos padronizados THEN o servidor permite a leitura (`200 OK`).

R2. WHEN a Logística atualizar especificações técnicas de um produto do catálogo THE CRM SHALL persistir SKU, descrição internacional, categoria, NCM, status ativo e dimensões de caixa/peso sem alterar preços comerciais, e SHALL calcular caixas, cubagem em m³ e peso bruto total no servidor para qualquer quantidade informada. [fontes: `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §3 Bloco B e §4 regra 2; `keel/backlog.md` CRM-014 e CRM-018]

- AC-2.1 GIVEN um produto existente no catálogo WHEN a Logística atualizar SKU, NCM, `unidades_por_caixa = 12`, caixa `30 x 20 x 25 cm` e `caixa_peso_bruto_kg = 4.5` THEN os dados logísticos são salvos, `ReferencePrice` e `MinimumPrice` permanecem inalterados e o produto continua visível ao Comercial.
- AC-2.2 GIVEN um produto com SKU já cadastrado WHEN a Logística tentar atribuir o mesmo SKU (ignorando caixa e espaços) a outro produto THEN o servidor rejeita com `409 Conflict`.
- AC-2.3 GIVEN um produto com `unidades_por_caixa = 12`, caixa `30 x 20 x 25 cm` (0,015 m³/caixa) e `caixa_peso_bruto_kg = 4.5` WHEN consultar cubagem para `quantity = 25` THEN o servidor retorna `3` caixas estimadas (teto de 25/12), `0.045` m³ de cubagem total e `13.5` kg de peso bruto total.
- AC-2.4 GIVEN um produto sem dimensões completas cadastradas ou uma requisição com `quantity` menor ou igual a zero WHEN consultar o cálculo de cubagem THEN o servidor responde `400 Bad Request` com mensagem explícita.

R3. WHEN a Logística cadastrar ou consultar lotes de estoque no galpão THE CRM SHALL controlar `quantidade_fisica`, `quantidade_reservada` e `quantidade_disponivel = quantidade_fisica - quantidade_reservada` por produto e lote, impedindo saldos negativos ou reserva acima do físico. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.3; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §3 Bloco B; `keel/backlog.md` CRM-015]

- AC-3.1 GIVEN um produto existente WHEN a Logística cadastrar o lote `LOT-2026-01` com `quantidade_fisica = 100` e validade `2027-12-31` THEN a consulta de estoque exibe o lote com físico `100`, reservado `0` e disponível `100`, além do total consolidado do produto.
- AC-3.2 GIVEN um produto com o lote `LOT-2026-01` já cadastrado WHEN a Logística tentar criar outro registro para o mesmo produto e lote (normalizado) THEN o servidor rejeita com `409 Conflict`.
- AC-3.3 GIVEN múltiplos lotes do mesmo produto com datas de validade distintas WHEN consultar o estoque do produto THEN os lotes retornam ordenados por validade crescente (FEFO), com lotes sem validade ao final.

R4. WHEN a Logística registrar uma movimentação de estoque (`Inbound`, `Outbound` ou `Adjustment`) THE CRM SHALL exigir motivo não vazio, atualizar o saldo físico atomicamente validando `quantidade_fisica >= quantidade_reservada`, e gravar um registro imutável na trilha de movimentações e em `logs_auditoria`. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.3 e §5; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §3 Blocos A–B; `keel/backlog.md` CRM-017]

- AC-4.1 GIVEN um lote com físico `100` e reservado `20` WHEN a Logística registrar `Inbound` de `50` com motivo `"Reposição fornecedor NF 123"` THEN o saldo físico passa a `150`, o disponível a `130` e a movimentação aparece no histórico com autor, motivo, saldo anterior, variação e saldo novo.
- AC-4.2 GIVEN um lote com físico `100` e reservado `20` WHEN a Logística tentar registrar `Outbound` de `85` (deixaria físico `15`, menor que reservado `20`) THEN o servidor rejeita com `400 Bad Request` e mantém físico `100`.
- AC-4.3 GIVEN uma movimentação já gravada WHEN qualquer operação tentar alterá-la ou excluí-la no contexto EF Core THEN a operação falha por regra append-only (`InvalidOperationException`).

R5. WHEN a Logística gerenciar a tabela de prazos padronizados por país e modal THE CRM SHALL validar código ISO-2 do país, modal permitido (`Air`, `Sea`, `Road`, `Courier`) e dias úteis positivos, garantindo unicidade por par `(pais_destino, modal)` e permitindo consulta pelo Comercial. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.1 e §4.3; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §3 Bloco B; `keel/backlog.md` CRM-016]

- AC-5.1 GIVEN um usuário `LOGISTICA` WHEN cadastrar prazo para `US` + `Air` com `7` dias úteis e observação `"Courier expresso"` THEN a consulta `/api/logistics/lead-times/lookup?country=US&modal=Air` retorna `7` dias úteis tanto para Logística quanto para Comercial.
- AC-5.2 GIVEN um prazo já existente para `US` + `Air` WHEN tentar cadastrar outro para `us` + `Air` THEN o servidor rejeita com `409 Conflict`.
- AC-5.3 GIVEN `dias_uteis_estimados` menor ou igual a zero, país inválido (diferente de 2 letras) ou modal desconhecido WHEN salvar prazo THEN o servidor rejeita com `400 Bad Request`.

R6. WHEN um usuário autenticado acessar a interface web do CRM THE interface SHALL exibir o módulo **Logística** (Estoque, Cubagem & Prazos Padronizados) apenas para perfis autorizados, permitir a gestão completa de usuários `LOGISTICA` na aba de equipe e manter intactas todas as telas comerciais existentes. [fonte: `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` §1 e §2 Tela 4, Aba 3]

- AC-6.1 GIVEN um usuário `LOGISTICA` autenticado na UI WHEN a página carregar THEN o menu exibe o módulo **Logística** com subabas **Estoque & Cubagem** e **Prazos Padronizados**, ocultando abas exclusivas de Vendas e Administração.
- AC-6.2 GIVEN um usuário `Master global` ou `ADMINISTRATIVO` na aba **Equipe e Permissões** WHEN abrir o formulário de criação/edição de usuário THEN a opção `Logística` (`LOGISTICA` / `LOGISTICA`) está disponível e funcional.

## Obrigações explícitas

- Casos de borda: criação de lote com `quantidade_fisica = 0` é permitida (pré-cadastro de lote aguardando entrada); SKU vazio ou apenas espaços é tratado como `null` (não gera conflito de unicidade); ajuste de inventário (`Adjustment`) para o mesmo valor atual é rejeitado como sem alteração efetiva; concorrência otimista em alterações simultâneas do mesmo lote retorna `409 Conflict`.
- Invariantes: `quantidade_fisica` maior ou igual a 0, `quantidade_reservada` entre 0 e `quantidade_fisica`, `dias_uteis_estimados` maior que 0, dimensões de caixa quando informadas são estritamente positivas; registros de `logistica.estoque_movimentacoes` são estritamente append-only.
- Comportamento existente que não muda: todos os 61+ testes existentes de autenticação, clientes, oportunidades, catálogo comercial, propostas, gamificação e WhatsApp devem continuar passando sem quebra de contrato em `/api/catalog/products` (`name`, `referencePrice`, `minimumPrice`).
- Erros e respostas: validação de entrada retorna `400 Bad Request` com `{ "error": "..." }`; violação de unicidade ou concorrência retorna `409 Conflict`; recurso inexistente retorna `404 Not Found`; acesso sem permissão retorna `403 Forbidden`; operações de escrita continuam exigindo cookie de sessão válido e token CSRF.

## Perguntas e premissas

- Nenhuma pergunta aberta. Todas as decisões estruturais da Fase 2 foram confirmadas pelo usuário em 2026-12-03.

## Conflitos entre fontes

- `keel/product.md` ("Direção técnica proposta") cita microsserviços separados como alvo de longo prazo, enquanto o código atual é um monólito modular ASP.NET Core. Decisão do usuário em 2026-12-03: manter a Logística em módulo isolado (`Logistics`) e schema `logistica` dentro de `Renaissance.Api`, preservando fronteiras limpas para eventual extração futura.
- `docs/DER` Bloco B define `produtos` com `preco_tabela_usd`, enquanto o MVP Comercial já implementou `comercial.catalogo_produtos` com `preco_referencia` e `preco_minimo`. Decisão: evoluir `comercial.catalogo_produtos` com colunas logísticas opcionais para evitar duplicação de cadastro de produto e manter compatibilidade total com propostas e pedidos existentes.
- `docs/DER` Bloco B lista modais `AEREO`, `MARITIMO`, `RODOVIARIO` em `prazos_padronizados`, enquanto Bloco C (`invoices`) também lista `COURIER`. Decisão: suportar os 4 modais (`Air`, `Sea`, `Road`, `Courier`) desde a matriz de prazos padronizados.

## Alterações após confirmação

- Não aplicável.
