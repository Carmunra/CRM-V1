# Backlog inicial — CRM de cosméticos e exportação

**Estado:** proposta para refinamento; não há histórias aprovadas, código de aplicação ou estimativas fechadas. **Primeira implantação documentada:** Renaissance. **Reuso planejado:** Prime Beauty, outro cliente do mesmo negócio (usuário, 2026-11-23). Os IDs `CRM-001` etc. identificam itens deste backlog; ao executar uma história, abra sua pasta em `keel/features/` e refine requisitos e tarefas pelo fluxo em `AGENTS.md`.

## Fontes e leitura

| Sigla | Fonte | Seções relevantes |
| --- | --- | --- |
| VIS | `docs/Documento de Visão - CRM Renaissance.md` | 3–6 |
| PRD | `docs/PRD Corporativo - CRM Renaissance.md` | 2–5; RN-V01–03, RN-F01–02, RN-L01–02 |
| DER | `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` | 3, blocos A–G; 4, regras 1–5 |
| UX | `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` | 1–2, telas 1–7 |
| STK | `docs/STACK Tecnologico - CRM Renaissance.md` | 1–4 |
| USR | Esclarecimento do usuário em 2026-11-23 | Renaissance primeiro, Prime Beauty depois |

**Prioridade proposta:** P0 = caminho essencial e controles para uma operação inicial; P1 = capacidades comerciais e operacionais descritas; P2 = módulos de apoio e expansão. A prioridade não declara que a funcionalidade foi aprovada nem resolve as perguntas abertas. **Dependências:** IDs mínimos para começar o item, sujeitos ao refinamento. **Critério:** resultado observável preliminar, a ser detalhado em `requirements.md` com regras e exemplos.

## Marcos sugeridos

| Marco | Resultado demonstrável | Itens |
| --- | --- | --- |
| M0 — base | Código versionado, aplicação executável, identidade e acesso por perfil | CRM-001–006 |
| M1 — primeiro fluxo completo | Cliente → oportunidade → Invoice → pagamento → ordem logística → entrega, com política sanitária definida | CRM-007–010, CRM-014–016, CRM-020–021, CRM-025–029, CRM-038–039 |
| M2 — operação comercial completa | Feedback, estoque, prazos, desconto, cubagem, documentos e relatórios | CRM-011–013, CRM-017–019, CRM-022–024, CRM-030–034 |
| M3 — gestão e reuso | Indicadores, contratos, RH, alertas e segunda marca | CRM-035–037, CRM-040–047 |

## E0 — Descoberta e preparação

| ID | P | História / entrega | Critério preliminar | Dep. | Fonte |
| --- | --- | --- | --- | --- | --- |
| CRM-001 | P0 | Mapear planilha/processo atual para entidades, responsáveis e fluxo | Cada aba/campo do material de origem tem destino, regra ou descarte justificado; lacunas e exemplos reais registrados | — | VIS §7; PRD §1–4; USR: planilha operacional citada antes, não está nesta pasta |
| CRM-002 | P0 | Decidir escopo da primeira entrega e políticas pendentes | Decisões D1–D10 abaixo têm dono e resposta antes da história dependente | CRM-001 | VIS §7; PRD §3–4; DER §4 |
| CRM-003 | P0 | Criar repositório, solução e execução local mínima | UI, API e banco sobem localmente; comando de build/teste documentado e rodado | CRM-002 | STK §1–3 |
| CRM-004 | P0 | Estruturar persistência, migrações e auditoria básica | Esquema inicial é reproduzível em banco vazio; ações críticas preservam autor, ação e horário | CRM-003 | DER §1, §3 Bloco A; VIS §6 |

## E1 — Identidade, permissões e experiência comum

| ID | P | História / entrega | Critério preliminar | Dep. | Fonte |
| --- | --- | --- | --- | --- | --- |
| CRM-005 | P0 | Autenticar usuários e administrar contas ativas | Usuário ativo entra; credencial inválida ou conta inativa não acessa áreas protegidas | CRM-004 | PRD §2; DER §3 Bloco A; STK §2.2 |
| CRM-006 | P0 | Autorizar por departamento na API e exibir navegação permitida | Vendedor não lê endpoints de RH/Jurídico/Financeiro; menus condizem com permissões sem substituí-las | CRM-005 | PRD §2, §5; VIS §6; UX §1; DER §1 |
| CRM-007 | P0 | Cadastrar clientes internacionais e contatos | Cliente fica associado ao responsável e pode ser recuperado para uma oportunidade | CRM-006 | VIS §4.1; DER §3 Bloco C; UX tela 1 |
| CRM-008 | P0 | Criar oportunidade ligada ao cliente | Uma oportunidade recém-criada aparece em Prospecção para o vendedor responsável | CRM-007 | PRD §4.1; DER §3 Bloco C; UX tela 1 |
| CRM-009 | P0 | Mover oportunidades pelo funil | Etapas ativas persistem e o quadro mostra a etapa atual após recarregar | CRM-008 | PRD §4.1; UX tela 1 |
| CRM-010 | P0 | Pausar/encerrar oportunidade com campos obrigatórios | Pausa exige data de follow-up; encerramento exige motivo; dados ficam consultáveis | CRM-009 | PRD §4.1; DER §3 Bloco C; UX tela 1 |
| CRM-011 | P1 | Registrar contatos e feedback imutável | Interação exibe canal, texto, autor e data em ordem cronológica; não há exclusão após envio | CRM-008 | PRD §4.1 RN-V03; DER §3 Bloco C, §4 regra 5; UX tela 1 |
| CRM-012 | P1 | Filtrar pipeline e exibir detalhes do card | Filtros por cliente, país, período e status e a gaveta de detalhes retornam dados coerentes | CRM-009, CRM-011 | UX tela 1 |
| CRM-013 | P1 | Busca global com acesso por perfil | Busca por Invoice, cliente, SKU ou AWB/BL retorna somente resultados autorizados | CRM-006, CRM-026 | UX §1 |

## E2 — Catálogo, estoque e prazo

| ID | P | História / entrega | Critério preliminar | Dep. | Fonte |
| --- | --- | --- | --- | --- | --- |
| CRM-014 | P0 | Cadastrar SKU e preço de tabela | Produto ativo pode ser selecionado no rascunho, com descrição e preço | CRM-004, CRM-006 | DER §3 Bloco B; PRD §4.3 |
| CRM-015 | P0 | Registrar saldo físico e reservado por lote | Saldo consultado mostra físico, reservado e disponibilidade calculada sem valores negativos | CRM-014 | DER §3 Bloco B; PRD §4.3 |
| CRM-016 | P0 | Configurar prazo padrão por país/modal | Consulta de destino e modal conhecidos retorna prazo configurado | CRM-004, CRM-006 | PRD §4.1, §4.3; DER §3 Bloco B |
| CRM-017 | P1 | Movimentar estoque com trilha de auditoria | Alteração de quantidade registra motivo/autor e aparece no histórico | CRM-015, CRM-004 | PRD §4.3, §5; DER §3 Blocos A–B |
| CRM-018 | P1 | Calcular caixas, cubagem e peso de um item | Quantidade e dimensões produzem estimativa verificável em caixas, m³ e kg | CRM-014 | DER §3 Bloco B, §4 regra 2; UX tela 2 |
| CRM-019 | P1 | Sinalizar reposição e responder prazo especial | Só item sem disponibilidade ou frete especial abre solicitação; resposta fica vinculada ao rascunho | CRM-015, CRM-020 | PRD §4.1 RN-V01, §4.3; UX telas 2 e 4 |

## E3 — Negociação, Invoice e aprovação comercial

| ID | P | História / entrega | Critério preliminar | Dep. | Fonte |
| --- | --- | --- | --- | --- | --- |
| CRM-020 | P0 | Salvar rascunho de Invoice com itens e valores | Vendedor inclui cliente, destino, moeda, itens e quantidades; total é recalculado ao editar | CRM-007, CRM-014, CRM-006 | PRD §4.1 RN-V01; DER §3 Bloco C; UX tela 2 |
| CRM-021 | P0 | Emitir Invoice final e criar pedido financeiro | Emissão gera código único, snapshots do emitente/cliente e status Aguardando Pagamento; reenvio não duplica pedido | CRM-020, CRM-015; decisões D1, D2, D3 | PRD §4.1 RN-V01–02; DER §4 regra 1; VIS §5 |
| CRM-022 | P1 | Aplicar prazo/estoque disponível no rascunho | Item com disponibilidade e destino configurado mostra prazo; item sem saldo fica pendente de resposta | CRM-015, CRM-016, CRM-020 | PRD §4.1 RN-V01; UX tela 2 |
| CRM-023 | P1 | Solicitar e decidir desconto fora da tabela | Emissão com desconto sujeito a alçada permanece bloqueada até decisão registrada e auditada | CRM-020, CRM-006; decisão D4 | PRD §2, §4.1, §4.4; UX telas 2 e 7 |
| CRM-024 | P1 | Gerar PDF da Commercial Invoice | Documento corresponde à Invoice emitida e aos snapshots, acessível ao perfil autorizado | CRM-021, CRM-031; decisão D8 | STK §2.3, §3.2; UX tela 2; DER §4 regra 1 |

## E4 — Pagamento e trava financeira

| ID | P | História / entrega | Critério preliminar | Dep. | Fonte |
| --- | --- | --- | --- | --- | --- |
| CRM-025 | P0 | Exibir fila financeira de Invoices emitidas | Financeiro vê somente emitidas pendentes/confirmadas com valor, moeda, data e cliente | CRM-021, CRM-006 | PRD §4.2; UX tela 3 |
| CRM-026 | P0 | Confirmar compensação e liberar ordem logística atomicamente | Financeiro autorizado registra dados do recebimento e uma única ordem nasce; sem confirmação, nenhuma ordem/separação é possível | CRM-021, CRM-025, CRM-015; decisão D5 | PRD §4.2 RN-F01–02; DER §3 Blocos D–E, §4 regra 4; UX tela 3 |
| CRM-027 | P1 | Anexar comprovante/SWIFT com acesso controlado | Comprovante é privado, associado ao pagamento e legível somente pelos perfis autorizados | CRM-026, CRM-031 | PRD §4.2, §5; UX tela 3; STK §3.3 |

## E5 — Expedição e entrega internacional

| ID | P | História / entrega | Critério preliminar | Dep. | Fonte |
| --- | --- | --- | --- | --- | --- |
| CRM-028 | P0 | Iniciar separação apenas para ordem liberada | Ordem confirmada muda para Em Separação com baixa física uma vez; tentativa sem pagamento falha | CRM-026; decisão D1 | PRD §4.2 RN-F01, §4.3 RN-L01; DER §4 regra 4 |
| CRM-029 | P0 | Expedir e concluir entrega | Expedição exige transportadora e rastreio; entrega exige comprovante POD e data | CRM-028, CRM-031 | PRD §4.3; DER §3 Bloco E; UX tela 4 |
| CRM-030 | P1 | Registrar ocorrência aduaneira ou de transporte | Tipo, descrição e plano de ação são obrigatórios; ocorrência aberta aparece como alerta | CRM-029 | PRD §4.3 RN-L02; DER §3 Bloco E; UX telas 4 e 7 |
| CRM-031 | P0 | Guardar arquivos privados e controlar download | API verifica perfil antes de emitir URL temporária; anexo não fica público | CRM-006, CRM-003 | DER §1; STK §3.3; PRD §5 |
| CRM-032 | P1 | Gerar Packing List a partir de itens e cubagem | Documento contém quantidades e dados de volumes coerentes com a Invoice/expedição | CRM-018, CRM-021, CRM-031; decisão D8 | STK §2.3, §3.2; UX tela 4 |

## E6 — Relatórios, notificações e gestão

| ID | P | História / entrega | Critério preliminar | Dep. | Fonte |
| --- | --- | --- | --- | --- | --- |
| CRM-033 | P1 | Report diário por vendedor | Contatos e movimentos do dia aparecem com origem; PDF/Excel podem ser obtidos | CRM-011, CRM-009; decisão D7 | PRD §4.1; UX tela 1; STK §2.3 |
| CRM-034 | P1 | Report semanal de performance | Relatório reúne prospecção, avanço, perdas/pausas e Invoices da semana | CRM-033, CRM-021; decisão D7 | PRD §4.1; UX tela 1 |
| CRM-035 | P2 | Dashboard executivo por domínio | Indicadores de vendas, recebimentos, expedições e alertas derivam de dados existentes | CRM-026, CRM-029, CRM-030 | VIS §4.4; PRD §4.4; UX tela 7 |
| CRM-036 | P2 | Central de notificações e alertas | Eventos de pagamento, prazo e ocorrência chegam ao perfil destinatário sem expor dados proibidos | CRM-006, CRM-019, CRM-026, CRM-030 | UX §1; PRD §4.2–4.3 |
| CRM-037 | P2 | Exportar relatórios gerenciais | Diretoria obtém planilha de indicadores consolidados com escopo de dados permitido | CRM-035 | STK §2.3; PRD §4.4 |

## E7 — Jurídico, regulatório e RH

| ID | P | História / entrega | Critério preliminar | Dep. | Fonte |
| --- | --- | --- | --- | --- | --- |
| CRM-038 | P0 | Cadastrar registro sanitário por produto e país | Jurídico informa órgão, status, validade e documento; vínculo é consultável | CRM-014, CRM-031 | PRD §4.6; DER §3 Bloco F; UX tela 6 |
| CRM-039 | P0 | Validar registro na emissão e liberação | Resultado por item e destino é exibido e tratado segundo política decidida; casos vencido/ausente são testados | CRM-038, CRM-021, CRM-026; decisão D6 | DER §4 regra 3; UX tela 2; PRD §4.6 |
| CRM-040 | P2 | Repositório de contratos corporativos | Jurídico cadastra categoria, parte, vigência, estado e documento privado | CRM-031, CRM-006 | VIS §4.6; PRD §4.6; DER §3 Bloco F; UX tela 6 |
| CRM-041 | P2 | Alertar vencimento de contrato e registro | Responsáveis veem alertas conforme datas e antecedência configuradas | CRM-038, CRM-040, CRM-036 | VIS §4.6; PRD §4.6; STK §2.3 |
| CRM-042 | P2 | Consultar exigências por país | Usuário autorizado encontra a exigência cadastrada e sua fonte/versão | CRM-038; decisão D6 | PRD §4.6 |
| CRM-043 | P2 | Cadastrar pessoas CLT/PJ e contratos | RH consulta cadastro, vínculo, vigência e documentos sem acesso por outras áreas | CRM-006, CRM-031 | VIS §4.5; PRD §4.5; DER §3 Bloco G; UX tela 5 |
| CRM-044 | P2 | Calcular períodos e saldo de férias | RH vê período aquisitivo e saldo coerentes com os dados cadastrados | CRM-043; decisão D9 | PRD §4.5; UX tela 5 |
| CRM-045 | P2 | Solicitar, decidir e visualizar férias | Solicitação registra decisão; calendário reflete ausências aprovadas | CRM-044 | VIS §4.5; PRD §4.5; UX tela 5 |

## E8 — Reuso para outro cliente e qualidade operacional

| ID | P | História / entrega | Critério preliminar | Dep. | Fonte |
| --- | --- | --- | --- | --- | --- |
| CRM-046 | P1 | Configurar identidade e emitente sem código da marca fixo | Nome, logo, endereço e dados bancários vêm de configuração e são congelados na Invoice final | CRM-021; decisão D10 | DER §3 Blocos A/C, §4 regra 1; USR |
| CRM-047 | P2 | Preparar implantação Prime Beauty com dados isolados | Uma segunda instância/configuração exibe marca e emitente corretos, sem acessar dados da primeira | CRM-046; decisão D10 | USR; DER §1–3 |
| CRM-048 | P1 | Provar permissões e transições críticas em integração | Testes reproduzem tentativa sem perfil, emissão duplicada, pagamento duplicado e separação sem confirmação | CRM-026, CRM-028 | PRD §2, §4; DER §4; VIS §6 |
| CRM-049 | P1 | Automatizar build, teste e recuperação operacional | Pipeline falha ao quebrar testes; restore de banco/arquivos é documentado e exercitado | CRM-003, CRM-031 | STK §3.4; VIS §6 |

## Decisões e conflitos a resolver

| ID | Pergunta objetiva / conflito entre fontes | Efeito no backlog |
| --- | --- | --- |
| D1 | Como reservar estoque quando duas Invoices competem pelo mesmo lote? Há reserva na emissão (PRD RN-V02), baixa física na separação (PRD RN-L01) e rascunho que admite falta de estoque (PRD RN-V01); falta regra de disponibilidade, liberação e cancelamento. | CRM-015, CRM-021, CRM-026, CRM-028 |
| D2 | Qual é o limite da emissão com item sem estoque após resposta da Logística: reserva zero, previsão ou pedido parcial? | CRM-019, CRM-021 |
| D3 | Quais campos e estados tornam uma Invoice final válida, inclusive impostos, Incoterms, frete e cancelamento? O DER enumera mais dados que o fluxo explica. | CRM-020–024 |
| D4 | Qual desconto dispara aprovação, quem aprova e o que ocorre após rejeição? | CRM-023 |
| D5 | Pagamento exige valor integral e mesma moeda, ou há pagamentos parciais/diferença cambial? O DER prevê um pagamento único por Invoice. | CRM-026 |
| D6 | Registro sanitário vencido/ausente bloqueia a emissão, a expedição ou apenas alerta? O DER usa “bloqueante/preventivo” sem escolher. A validação regulatória precisa de responsável e política por país. | CRM-039, CRM-042; potencial bloqueio de M1 |
| D7 | Movimentação de etapa precisa de evento próprio? O report exige movimentos, mas o DER só descreve etapa atual e interações. | CRM-009, CRM-033–034 |
| D8 | Quando gerar PDF/packing list: emissão, após pagamento ou na expedição? STK §3.2 sugere ambos na emissão; UX tela 4 pede packing list na expedição. | CRM-024, CRM-032 |
| D9 | Quais regras de férias/contrato se aplicam a CLT e PJ, e quem é o aprovador? Não inferir regra legal de cadastro. | CRM-043–045 |
| D10 | Reuso entre Renaissance e Prime Beauty será por instalações separadas com configuração ou por multiempresa em uma instância? Dados e permissões devem permanecer segregados. | CRM-004, CRM-046–047 |

## Primeira fatia para refinamento no Keel

**CRM-003 — execução local mínima**, seguida por **CRM-005/006 — identidade e autorização**, **CRM-007/008 — cliente e oportunidade**. Antes da Invoice, fechar D1–D6 para evitar reescrever estoque, pagamento e validação sanitária. A lista é uma proposta de sequência, não uma autorização para implementar. A tarefa CRM-001 depende de receber/identificar a planilha operacional fora desta pasta.
