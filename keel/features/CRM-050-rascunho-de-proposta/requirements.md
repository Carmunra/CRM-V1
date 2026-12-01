# CRM-050 — Rascunho de proposta comercial

Source: [Chat 6](../../../docs/Roteiro%20de%20trabalho%20-%20MVP%20Comercial.md#chat-6--itens-preços-e-rascunho-de-proposta) · Folder: keel/features/CRM-050-rascunho-de-proposta/ · Level: with-design
Status: confirmed by Jonathan Dantas on 2026-11-29

<!-- frozen after approval: start -->
## Original story

> ## Chat 6 — Itens, preços e rascunho de proposta
>
> Prepare uma história própria para proposta com base nas decisões aprovadas no Chat 1. Consulte os requisitos do MVP, o código relacionado e os trechos pertinentes do DER. Apresente o design de dados e as tarefas para aprovação. Vincule o rascunho à oportunidade, implemente itens e preços no formato acordado e calcule os totais no servidor.
>
> **Saída esperada** — Crie uma proposta, altere um item e confira o total recalculado contra o valor esperado para o exemplo.

## Goal

Permitir que o Comercial monte e edite um rascunho de proposta a partir de uma oportunidade e confira o total calculado. [fonte: roteiro do MVP, Chat 6]

## Out of scope

- Emissão, versão, PDF, envio e resultado comercial pertencem ao Chat 7. [fonte: roteiro do MVP, Chat 7]
- O frete e o desconto entram no cálculo no Chat 7. [source: dev on 2026-11-29]
- A decisão da gerência e o bloqueio de emissão enquanto houver aprovação pendente serão implementados no fluxo de emissão do Chat 7. [fontes: CRM-001, AC-1.5; roteiro do MVP, Chat 7; usuário em 2026-11-29]
- Invoice final, pedido financeiro, cobrança, reserva de estoque e liberação logística ficam fora do MVP Comercial. [fontes: CRM-001, “Objetivo”; Escopo e Fluxo, “Fora da primeira entrega”]

## Rules and acceptance criteria

R1. WHEN o Comercial montar um rascunho a partir de uma oportunidade THE CRM SHALL salvar a proposta em USD, associada à oportunidade e ao cliente dela. [fontes: roteiro do MVP, Chat 6; CRM-001, R5 e R6; Escopo e Fluxo, “Fluxo mínimo de ponta a ponta”, passo 4]
  - AC-1.1 GIVEN uma oportunidade de um cliente WHEN o vendedor responsável salvar e reabrir um rascunho THEN a proposta aparece na oportunidade com o cliente e a moeda USD.
  - AC-1.2 GIVEN um cliente com uma proposta anterior WHEN o Comercial salvar outra proposta para uma compra distinta THEN as duas propostas mantêm itens e valores próprios.

R2. WHEN o responsável incluir um item no rascunho THE CRM SHALL admitir produto com preço cadastrado ou item livre com preço digitado, ambos com quantidade e preço unitário da proposta. [fonte: CRM-001, R4 e “Mapeamento da operação”]
  - AC-2.1 GIVEN um produto com preço cadastrado WHEN o vendedor selecioná-lo THEN o rascunho recebe o produto e o preço de referência, ajustável dentro da regra de preço mínimo.
  - AC-2.2 GIVEN um item livre WHEN o vendedor salvar descrição, quantidade e um preço positivo em USD THEN o rascunho conserva os dados informados mesmo se o preço for inferior ao mínimo cadastrado para um produto de catálogo. [source: dev on 2026-11-27]

R3. IF um vendedor salvar um rascunho com preço de catálogo abaixo do mínimo cadastrado para o produto THEN THE CRM SHALL preservar o valor informado e salvar o rascunho como pendente de aprovação da gerência comercial. [fontes: CRM-001, R4 e AC-1.5; dev on 2026-11-29]
  - AC-3.1 GIVEN um produto com preço mínimo configurado WHEN o responsável ajustar o preço exatamente para esse mínimo THEN o ajuste está dentro do limite permitido ao vendedor.
  - AC-3.2 GIVEN um produto com preço mínimo de US$ 10,00 WHEN o vendedor responsável salvar um rascunho com esse produto a US$ 9,00 e reabri-lo THEN o preço de US$ 9,00 permanece salvo e o rascunho aparece como pendente de aprovação.

R4. WHEN um rascunho for salvo ou um item for alterado THE CRM SHALL calcular no servidor a soma de quantidade × preço unitário de todos os itens e usar essa soma como subtotal e total do rascunho no Chat 6. [fontes: roteiro do MVP, Chat 6; Escopo e Fluxo, “Fluxo mínimo de ponta a ponta”, passo 4; dev on 2026-11-29]
  - AC-4.1 GIVEN um rascunho com duas unidades de um item a US$ 10,00 WHEN o responsável salvar o rascunho e depois alterar a quantidade para três THEN a consulta apresenta total inicial de US$ 20,00 e total atualizado de US$ 30,00.
  - AC-4.2 GIVEN um rascunho com duas unidades a US$ 10,00 e três unidades de outro item a US$ 5,00 WHEN o responsável salvar e reabrir o rascunho THEN o subtotal e o total são US$ 35,00.

R5. THE CRM SHALL permitir a consulta de propostas ao Comercial e limitar a edição ao vendedor responsável e à gerência comercial. [fonte: CRM-001, R3]
  - AC-5.1 GIVEN uma proposta sob responsabilidade de outro vendedor WHEN um usuário do Comercial sem perfil gerencial consultar e tentar editar a proposta diretamente no servidor THEN a consulta é permitida e a edição é recusada sem alterar a proposta.
  - AC-5.2 GIVEN uma proposta sob responsabilidade de um vendedor WHEN um gerente comercial fizer uma edição válida THEN o CRM salva a alteração.

R6. IF um item novo ou editado tiver quantidade não positiva ou fracionária, ou preço unitário em USD não positivo ou com mais de duas casas decimais THEN THE CRM SHALL rejeitar a gravação no servidor e preservar os dados já salvos. [source: dev on 2026-11-29]
  - AC-6.1 GIVEN um rascunho com um item existente WHEN o vendedor enviar quantidade zero, negativa ou fracionária THEN a alteração é recusada e a quantidade salva permanece igual.
  - AC-6.2 GIVEN um rascunho com um item existente WHEN o vendedor enviar preço unitário zero, negativo ou com mais de duas casas decimais THEN a alteração é recusada e o preço salvo permanece igual.

R7. THE CRM SHALL permitir que todo o Comercial consulte o catálogo e selecione produtos nas propostas, e SHALL reservar à gerência comercial o cadastro e a alteração de produtos, preços de referência e preços mínimos. [fontes: CRM-001, R3 e R4; `keel/backlog.md`, CRM-014; dev on 2026-11-29]
  - AC-7.1 GIVEN um vendedor do Comercial sem perfil gerencial WHEN ele consultar o catálogo e selecionar um produto em sua proposta THEN o CRM permite as duas ações.
  - AC-7.2 GIVEN um vendedor do Comercial sem perfil gerencial WHEN ele solicitar diretamente à API o cadastro ou a alteração de um produto ou de seus preços de referência ou mínimo THEN o servidor recusa a operação e preserva o catálogo.
  - AC-7.3 GIVEN um gerente comercial WHEN ele enviar dados válidos para cadastrar ou alterar um produto e seus preços de referência e mínimo THEN os valores atualizados ficam disponíveis na consulta ao catálogo.

## Explicit obligations

- O fluxo de rascunho, itens, preços e cálculo pertence a Vendas/Comercial. Criar ou editar uma proposta deve funcionar sem serviços de Logística ou RH em execução. [fontes: `keel/product.md`, “Direção técnica proposta”; roteiro do MVP, Chat 6; usuário em 2026-11-29]
- A oportunidade já referencia cliente e vendedor responsável. A consulta do funil e o histórico de interações continuam disponíveis. [fontes: `src/Renaissance.Api/Data/CrmDbContext.cs:231`, `:232`; `src/Renaissance.Api/Opportunities/OpportunityService.cs:49`, `:169`]
- A carteira é consultável pelo Comercial. A edição de propostas é reservada ao responsável e à gerência comercial. [fonte: CRM-001, requisitos funcionais R3]
- O rascunho é uma cotação. Salvar ou editar valores conserva o fluxo comercial sem gerar pedido financeiro, reserva ou ordem logística. [fonte: CRM-001, “Objetivo”]
- A mesma validação de quantidade e preço unitário vale para produtos de catálogo e itens livres. [source: dev on 2026-11-29]

## Questions and assumptions

Nenhuma pergunta em aberto.

## Conflicts found

- O stack original descreve Vendas, Logística e RH no mesmo núcleo. A direção atual define fronteiras de serviço independentes para esses domínios. A CRM-050 trata o rascunho dentro de Vendas/Comercial. [fontes: `docs/STACK Tecnologico - CRM Renaissance.md`, §2.2; `keel/product.md`, “Direção técnica proposta”]
- O DER §3, Blocos B e C, documenta catálogo, preço e itens da Invoice. O Chat 1 distingue a proposta comercial da Invoice e admite itens livres em USD. [fontes: DER §3, Blocos B e C; CRM-001, requisitos funcionais R4/R6 e decisão sobre a Invoice]
- O escopo geral prevê frete e desconto quando aplicáveis. Para a entrega em etapas, o Chat 6 calcula o valor dos itens e o Chat 7 acrescenta os ajustes. [fontes: Escopo e Fluxo, “Dados mínimos propostos por etapa”; roteiro do MVP, Chat 6; dev on 2026-11-29]

## Changes after confirmation

not applicable
<!-- frozen after approval: end -->
