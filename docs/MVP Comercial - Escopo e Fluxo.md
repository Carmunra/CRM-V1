# MVP Comercial — escopo e fluxo de informações

**Estado:** proposta para revisão com Jonathan; não aprovada para implementação.
**Primeira operação:** Renaissance. Reuso para Prime Beauty será decidido depois.
**Objetivo:** permitir que o comercial cadastre clientes, acompanhe oportunidades em um Kanban e gere propostas comerciais vinculadas a essas oportunidades.

## Fontes e distinção de documentos

- `docs/Documento de Visão - CRM Renaissance.md`, seções 3, 4.1 e 5: atores, gestão comercial e fluxo futuro até a entrega.
- `docs/PRD Corporativo - CRM Renaissance.md`, seções 2, 3 e 4.1: perfis, etapas do funil, interações, rascunho e emissão de Invoice.
- `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md`, seção 3, Blocos B e C, e seção 4, regras 1 e 5: entidades propostas e histórico.
- `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md`, seção 2, telas 1 e 2: Kanban, detalhes da oportunidade e construtor de Invoice.
- Recorte do usuário nesta conversa: cadastro de clientes, Kanban e gerador de proposta como primeira entrega.

**Decisão proposta para o MVP:** proposta comercial é uma cotação enviada ao cliente, ainda não é a **Invoice final (Pedido)** descrita no PRD. Gerar ou enviar uma proposta não reserva estoque, não cria cobrança e não libera logística. A relação exata entre proposta aceita e Invoice será definida na etapa seguinte. O PRD atual não especifica integralmente uma entidade própria de proposta; modelo e formato abaixo são proposta de escopo, sujeitos a confirmação.

## Fluxo mínimo de ponta a ponta

1. **Cadastrar cliente.** O vendedor informa os dados necessários para contato e identificação, escolhe um responsável e salva o registro. O cliente pode existir sem oportunidade.
2. **Abrir oportunidade.** O vendedor seleciona um cliente existente, informa assunto/necessidade, país de destino quando aplicável e responsável. O sistema cria um card em **Prospecção**; cliente e oportunidade têm identidades próprias.
3. **Trabalhar o Kanban.** O vendedor registra contato e próximo passo, altera a etapa e consulta o histórico. As etapas propostas seguem o PRD: Prospecção → Abordagem → Conversa → Proposta Enviada → Negociação → Fechado/Ganho. Pausado exige data de follow-up; Encerrado exige motivo da perda.
4. **Montar proposta.** A partir da oportunidade, o vendedor seleciona destinatário, moeda e itens, informa quantidades e preços, condições comerciais e validade. O sistema calcula subtotal e total, guarda um rascunho editável e permite visualizar o documento.
5. **Emitir e acompanhar.** Ao confirmar os dados, o vendedor gera uma versão identificada da proposta em PDF. O sistema registra emissão, autor, data e versão. O envio ao cliente é registrado manualmente no MVP, com data e canal; esse registro permite mover a oportunidade para **Proposta Enviada**. Uma revisão gera nova versão e preserva a anterior.
6. **Registrar resultado.** O vendedor marca a proposta como aceita, recusada ou pendente e registra o resultado na oportunidade. Marcar **Fechado/Ganho** não aciona Financeiro nem cria Invoice nesta versão.

## Dados mínimos propostos por etapa

| Etapa | Entrada do usuário | Registro persistido | Saída para a etapa seguinte |
| --- | --- | --- | --- |
| Cliente | Razão social/nome, país, contato (nome e canal), responsável; identificação fiscal e endereços quando conhecidos | Cliente, contato e responsável; data/autor da criação | Cliente pesquisável e selecionável na oportunidade |
| Oportunidade | Cliente, título/necessidade, responsável, país de destino se aplicável | Oportunidade com etapa, datas e vínculo com cliente | Card em Prospecção e contexto para proposta |
| Kanban | Mudança de etapa, contato/observação, próximo passo; follow-up ou motivo ao sair do fluxo | Etapa atual e eventos de contato/movimentação com autor e data | Histórico consultável e contexto comercial atualizado |
| Rascunho da proposta | Cliente e oportunidade, moeda, itens, quantidades, preços, frete/desconto quando aplicáveis, condições e validade | Rascunho e itens com total calculado | Prévia para conferência antes da emissão |
| Proposta emitida | Confirmação dos dados do rascunho | Versão imutável do conteúdo emitido, PDF, identificador, autor e data | Arquivo para compartilhar; registro de envio e acompanhamento |
| Resultado | Status da proposta, observação e próximo passo | Resultado associado à versão e à oportunidade | Negociação, encerramento ou etapa Fechado/Ganho sem pedido financeiro |

Os campos acima são um **mínimo sugerido**, não um mapeamento concluído da planilha. A CRM-001 deve comparar cada aba/coluna da planilha com este fluxo e justificar inclusões, transformações e descartes.

## Regras observáveis para o primeiro uso

1. Após salvar um cliente, o vendedor consegue localizá-lo e abrir uma oportunidade vinculada a ele. Uma oportunidade não pode apontar para um cliente inexistente.
2. Depois de criar a oportunidade, o card aparece em Prospecção. Ao mudar de etapa e recarregar, a etapa persiste; o histórico informa autor e horário.
3. Pausar sem data de follow-up ou encerrar sem motivo é rejeitado pelo servidor. A interface mostra o campo necessário.
4. Alterar quantidade, preço ou desconto no rascunho recalcula o total. Valores inválidos não geram versão emitida.
5. A proposta emitida pode ser baixada pelos usuários autorizados e mantém o conteúdo que foi confirmado, mesmo se o cadastro do cliente ou os preços forem modificados depois.
6. Uma revisão gera nova versão; a versão anterior permanece consultável. Emissão repetida não deve gerar duplicatas acidentais.
7. Somente usuários autorizados acessam clientes, oportunidades e arquivos. A regra de permissão é verificada no servidor, conforme `docs/PRD Corporativo - CRM Renaissance.md`, seção 2, e `docs/Documento de Visão - CRM Renaissance.md`, seção 6.

## Ordem curta de entrega

| Fatia | Demonstração de aceite | Backlog relacionado |
| --- | --- | --- |
| Base mínima | Usuário autorizado entra e os dados sobrevivem a reinício; comando de execução documentado | CRM-003 a CRM-006 |
| Clientes | Criar, consultar e editar cliente e contato; selecionar cliente numa oportunidade | CRM-007 |
| Kanban | Abrir oportunidade, mover card, registrar contato, pausar/encerrar com validações | CRM-008 a CRM-012 |
| Proposta | Cadastrar itens/preços mínimos, editar rascunho, gerar PDF versionado, registrar envio e resultado | CRM-014 e uma história nova para proposta comercial; partes de CRM-020/024 exigem separação da Invoice |

## Fora da primeira entrega

Invoice final e pedido financeiro; confirmação de pagamento; estoque/reserva; prazo logístico automático; cubagem; validação sanitária; aprovação de descontos por alçada; expedição; relatórios automáticos; RH e Jurídico. Esses itens continuam documentados no backlog, mas não são condição para demonstrar o primeiro fluxo comercial. A interface não deve sugerir que uma proposta já seja pedido aprovado ou documento fiscal.

## Decisões para confirmar antes da implementação

1. **Catálogo:** os produtos/preços da proposta serão cadastrados no CRM desde o primeiro dia, ou itens livres poderão ser digitados? Qual é a lista de preços de referência?
2. **Documento:** qual modelo visual de proposta, campos obrigatórios, idiomas/moedas e dados do emitente devem aparecer no PDF? Há um exemplo aprovado?
3. **Acesso:** cada vendedor vê somente seus clientes/oportunidades ou toda a carteira comercial? Quem pode editar preços e emitir propostas?
4. **Cliente e oportunidade:** quais colunas da planilha atual são obrigatórias no primeiro cadastro? Pode haver mais de uma oportunidade para o mesmo cliente?
5. **Envio e resultado:** registrar envio manualmente é suficiente na primeira versão? Qual significado operacional de Fechado/Ganho antes da Invoice?
6. **Implantação:** ambiente inicial, contas de usuários e política de cópia/backup dos dados reais.

Até essas respostas e o mapeamento da planilha, os campos e fluxos deste arquivo são uma proposta de requisitos. Teste, build e execução da aplicação: **não disponíveis**, pois ainda não há código de CRM neste diretório.
