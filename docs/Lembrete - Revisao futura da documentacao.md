# Lembrete de revisão futura da documentação

Registrado em 27/11/2026. Pendências documentais adiadas por orientação do usuário, que considera que não afetam o estágio atual do projeto. Este lembrete não altera requisitos, aprovações ou o escopo vigente. [source: dev on 2026-11-27]

Retomar os itens abaixo quando o fluxo ou módulo correspondente entrar em planejamento. As sugestões registram pontos da revisão documental; não representam decisões de negócio já tomadas.

## Escopo e regras de negócio

- [ ] **Alinhar MVP e visão corporativa.** Explicitar que, no MVP, Fechado/Ganho não gera Invoice nem aciona Financeiro; no fluxo corporativo, gera pedido. Indicar qual documento rege cada entrega. Fontes: `MVP Comercial - Escopo e Fluxo.md`, “Fluxo mínimo de ponta a ponta”, itens 5–6; `PRD Corporativo - CRM Renaissance.md`, §4.1, “Fechado / Ganho”.
- [ ] **Unificar as travas de emissão de Invoice.** Conciliar a RN-V01, que limita os bloqueios a prazo e desconto, com a validação sanitária do DER. Definir alerta, bloqueio, exceções e tratamento de `NAO_APLICAVEL`. Fontes: PRD, §4.1, RN-V01; `DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md`, §3, Bloco F, e §4, regra 3.
- [ ] **Detalhar as permissões.** Esclarecer o alcance de “Todos os módulos” para Diretoria, o acesso a dados de RH/Jurídico, as ações permitidas e a abrangência da carteira comercial. Incluir o Administrador do Sistema na matriz. Fontes: PRD, §§2 e 5; `Documento de Visão - CRM Renaissance.md`, §§3 e 6; MVP, “Decisões para confirmar antes da implementação”, item 3.
- [ ] **Definir reserva de itens sem estoque.** Explicar o que ocorre quando há prazo aprovado, mas falta saldo físico; registrar cancelamento, liberação da reserva e concorrência pelo saldo. Fonte: PRD, §4.1, RN-V01 e RN-V02.
- [ ] **Definir os casos de pagamento.** Confirmar se pagamentos parciais, diferenças de valor e estornos serão suportados e quando o pagamento pode ser confirmado. Rever a relação de um pagamento por Invoice se necessário. Fontes: DER, §3, Bloco D (`invoice_id` único); PRD, §4.2.
- [ ] **Modelar a proposta comercial do MVP.** Documentar proposta, itens, versões imutáveis, PDF, envio e resultado, preservando a distinção da Invoice. Fontes: MVP, “Fluxo mínimo de ponta a ponta” e “Dados mínimos propostos por etapa”; DER, §3, Bloco C.

## Atualização e clareza dos documentos

- [ ] **Corrigir a informação de ausência de código.** O último parágrafo do MVP afirma que ainda não há código, enquanto o README já descreve a base e os comandos de build/teste. Registrar verificações conforme resultados reais, sem deduzir aprovação pela existência de comandos. Fontes: MVP, “Decisões para confirmar antes da implementação”, último parágrafo; `../README.md`, introdução e “Compilar e testar”.
- [ ] **Separar stack proposta e implementação atual.** Identificar o que é proposta, decisão confirmada e implementação existente. A stack descreve .NET 8/Next.js; o README descreve .NET 10/interface estática, e o projeto declara `net10.0`. Fontes: `STACK Tecnologico - CRM Renaissance.md`, §§1 e 2; `../README.md`, introdução; `../src/Renaissance.Api/Renaissance.Api.csproj`, `TargetFramework`.
- [ ] **Completar os estados de interface.** Acrescentar carregamento, erro, listas vazias e acesso negado. Especificar a fórmula e a base de aplicação do desconto, pois o resumo atual mistura valores monetários e percentual. Fonte: `Arquitetura de Telas - UX-UI - CRM Renaissance.md`, §2, especialmente Tela 2, “Rodapé & Travas de Emissão”.
- [ ] **Complementar a visão do produto.** Propor indicadores mensuráveis de sucesso e distinguir a primeira entrega da visão completa. Fontes: Documento de Visão, §§2 e 4; MVP, “Objetivo” e “Fora da primeira entrega”.
- [ ] **Harmonizar o registro de aprovações.** O roteiro determina que o usuário registre as aprovações; AGENTS.md permite ao agente executar `approve` após confirmação explícita. Esclarecer a orientação vigente, mantendo a exigência de confirmação. Fontes: `Roteiro de trabalho - MVP Comercial.md`, “Regras para todos os chats”, item sobre revisão e aprovações; `../AGENTS.md`, “Fluxo por história”, itens 3 e 5.

## Ao retomar

Conferir se cada pendência ainda se aplica, resolver as decisões de negócio com o responsável e atualizar os documentos relacionados de forma consistente. Marcar os itens somente após a revisão correspondente.
