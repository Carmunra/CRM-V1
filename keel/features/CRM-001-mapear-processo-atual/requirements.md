# CRM-001 — Mapear processo comercial e fechar escopo

Fonte: `keel/backlog.md` (CRM-001/002); `docs/MVP Comercial - Escopo e Fluxo.md` ("Decisão proposta para o MVP", "Fluxo mínimo de ponta a ponta", "Dados mínimos propostos por etapa", "Decisões para confirmar antes da implementação"). Nível: standard.
Status: escopo revisado e confirmado na conversa em 2026-11-23; aprovação Keel não registrada, conforme orientação do usuário.

## Objetivo e escopo

Definir o fluxo comercial inicial da Renaissance: cadastrar leads, acompanhar conversas e propostas, converter o lead em cliente após o primeiro pedido confirmado e manter o histórico para compras recorrentes. Proposta comercial é cotação; não cria Invoice, cobrança, reserva de estoque ou liberação logística. [fonte: resposta do usuário; `docs/MVP Comercial - Escopo e Fluxo.md`, "Decisão proposta para o MVP" e "Fora da primeira entrega"]

## Mapa de dados e responsáveis

Não há planilha operacional legada. O arquivo `CRM_Renaissance_Jira.csv` é um export do backlog. O processo abaixo será a definição inicial, sem migração de colunas antigas.

| Campo/dado | Responsável | Destino | Regra |
| --- | --- | --- | --- |
| Nome da Empresa | Comercial | Cadastro do lead/cliente | Obrigatório. |
| Telefone, E-mail, Nome do Responsável | Comercial | Contato do lead/cliente | Obrigatórios. |
| Instagram, Site | Comercial | Canais/perfis do lead/cliente | Obrigatórios. |
| Quantidade de seguidores no Instagram | Comercial | Perfil do lead/cliente | Obrigatória; armazenar número e data da atualização. |
| Tipo de Fornecedor: Clínica, Farmácia, Wholeseller, Distribuidor, Revendedor | Comercial | Classificação do lead/cliente | Campo separado do status Lead/Cliente. |
| Status do relacionamento: Lead ou Cliente | Vendedor | Cadastro do lead/cliente | Iniciar como Lead; vendedor altera para Cliente após confirmar o primeiro pedido. |
| Responsável comercial interno | Comercial/gerência | Cadastro e propostas | Todo o Comercial pode consultar a carteira; vendedor edita as próprias propostas; gerente pode editar propostas de outros vendedores. |
| Histórico de conversas e follow-up | Comercial | Linha do tempo permanente do cliente | Registrar interações e mudanças de etapa com autor/data, antes e depois da conversão. |
| Etapa comercial | Comercial | Acompanhamento do lead | Etapas informadas: Primeiro Contato, Em conversa, Negociação, Proposta Enviada. |
| Produto/preço cadastrado ou item/preço livre, quantidade | Comercial | Itens da proposta | Ambos os modos disponíveis. Vendedor pode alterar o preço da proposta, desde que não fique abaixo do mínimo configurado. |
| Preço abaixo do mínimo | Gerente aprova; vendedor solicita | Aprovação associada à proposta | Sugestão: exigir justificativa, registrar gerente, decisão, data e observação; bloquear emissão enquanto estiver pendente. |
| Moeda, idioma e PDF | Comercial | Proposta | USD; português, inglês ou espanhol. Modelo visual e dados do emitente ficam para etapa posterior. |
| Propostas e compras recorrentes | Comercial | Propostas vinculadas ao mesmo cliente | Um cliente mantém o histórico comum e pode ter várias propostas para compras diferentes. Cada proposta guarda seus próprios itens, valores e versões. |

## Organização acordada para Lead, Cliente, Kanban e propostas

Manter dois conceitos independentes:

1. **Status do cadastro:** Lead → Cliente. Muda manualmente pelo vendedor quando o primeiro pedido é confirmado.
2. **Etapa comercial:** Primeiro Contato → Em conversa → Negociação → Proposta Enviada. É o avanço do relacionamento de captação.

O cliente mantém o histórico de conversas após a conversão. Cada proposta fica vinculada ao cliente e acompanha seus próprios valores e versões; assim, várias compras/propostas não disputam uma única etapa no card do cliente. O Kanban acompanha Leads e o relacionamento; propostas posteriores ficam listadas no cadastro do Cliente. Jonathan confirmou esta organização na conversa de 2026-11-23.

## Regras e critérios de aceite

R1. O cadastro começa como Lead. Após confirmar o primeiro pedido, o vendedor pode mudar o status para Cliente; o histórico anterior permanece disponível. [fonte: resposta do usuário]

R2. Tipo de Fornecedor é uma classificação independente de Lead/Cliente; valores: Clínica, Farmácia, Wholeseller, Distribuidor, Revendedor. [fonte: resposta do usuário]

R3. Todo o Comercial pode consultar a carteira. Apenas o responsável edita sua proposta; gerentes também podem editar propostas de outros vendedores. [fonte: resposta do usuário]

R4. Vendedor pode usar produtos/preços cadastrados ou inserir itens/preços livres e ajustar o preço até o mínimo configurado. Preço menor depende de aprovação de gerente. [fonte: resposta do usuário; fluxo sugerido nesta história]

R5. O cliente pode receber várias propostas para compras recorrentes. Cada uma mantém itens, preço, versão e acompanhamento próprios, com histórico de relacionamento compartilhado no cliente. [fonte: resposta do usuário; versionamento proposto em `docs/MVP Comercial - Escopo e Fluxo.md`, "Regras observáveis para o primeiro uso"]

R6. Propostas são em USD, geráveis em português, inglês ou espanhol. O desenho visual e os dados completos do emitente serão decididos antes de implementar o PDF. [fonte: resposta do usuário]

- AC-1.1. Cadastro exige Nome da Empresa, Telefone, E-mail, Nome do Responsável, Instagram, Site, Tipo de Fornecedor e quantidade de seguidores.
- AC-1.2. Lead e Cliente são status separados do Tipo de Fornecedor e da etapa comercial.
- AC-1.3. Mudar Lead para Cliente não apaga conversas, etapas ou propostas anteriores.
- AC-1.4. Uma proposta nova para cliente existente não substitui versões nem propostas de outras compras.
- AC-1.5. Proposta abaixo do preço mínimo não pode ser emitida sem aprovação de gerente registrada.

## Fora do escopo

- Planilha legada/importação, pois o usuário confirmou que não utiliza planilha.
- Invoice final, cobrança, estoque, reserva, financeiro e logística.
- Fechar agora o layout final do PDF, dados completos do emitente e condições comerciais fixas.

## Pendências antes da história de geração de PDF

- [LATER] Definir layout do PDF, logo/dados do emitente e condições comerciais fixas antes da história de geração de PDF.

## Conflitos entre fontes

- O backlog CRM-020/021 trata Invoice como fatia P0; este MVP separa a proposta comercial de Invoice. [fonte: `keel/backlog.md`, CRM-020/021; `docs/MVP Comercial - Escopo e Fluxo.md`, "Decisão proposta para o MVP"]
- O PRD enumera etapas diferentes para o funil. Para esta entrega, foram registradas as quatro etapas indicadas pelo usuário; etapas de perda/pausa não foram incluídas por não terem sido solicitadas. [fonte: `docs/PRD Corporativo - CRM Renaissance.md`, seção 4.1; resposta do usuário]

## Alterações após confirmação

- 2026-11-23: usuário confirmou ausência de planilha legada, campos obrigatórios, categorias, acompanhamento recorrente, conversão manual após primeiro pedido, permissões, regra de preço mínimo, aprovador gerente, idiomas/moeda e a separação entre Lead/Cliente, etapa do Kanban e propostas individuais. Nenhuma aprovação Keel foi registrada.
