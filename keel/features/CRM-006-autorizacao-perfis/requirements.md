# CRM-006 - Autorização por departamento na API

Fonte: `keel/backlog.md`, CRM-006; `docs/PRD Corporativo - CRM Renaissance.md`, seções 2 e 5; `docs/Documento de Visão - CRM Renaissance.md`, seção 6; `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md`, seção 1; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md`, seções 1 e 3, Bloco A. Nível: with-design.
Status: aprovado para esta implementação; registro em `state.json` mantido pelo Codex após confirmação em conversa.

## História original

> Autorizar por departamento na API e exibir navegação permitida. Vendedor não lê endpoints de RH/Jurídico/Financeiro; menus condizem com permissões sem substituí-las. Dependência: CRM-005.

## Objetivo

Aplicar autorização no servidor para cada rota funcional do MVP, associando endpoint a policy baseada na identidade persistida. A interface poderá refletir as permissões, mas a API deve negar acesso direto não autorizado independentemente da navegação exibida.

## Fora do escopo

- Implementação das telas ou dos endpoints de negócio de RH, Jurídico, Financeiro e Logística.
- Row-level security e isolamento multiempresa.
- Gestão de escopo de dados distinta da carteira compartilhada; autorização de edição cruzada de proposta coberta pela policy Gerente Comercial.
- Menus ocultos como único controle de segurança.

## Regras e critérios de aceite

R1. Todo endpoint de negócio protegido exige autenticação válida; ausência ou invalidade resulta em 401. [fonte: PRD, seção 2; backlog, CRM-006]

R2. A API autoriza acesso por departamento e perfil/policy no servidor, não por parâmetro, cabeçalho ou estado de interface controlado pelo cliente. [fonte: STACK, seção 2.2; DER, seção 1]

R3. Na primeira versão, somente os departamentos `VENDAS` e `ADM` são autorizados. VENDAS acessa a carteira compartilhada; apenas perfil Gerente Comercial edita propostas de outro vendedor. ADM acessa operações comerciais implementadas e aprovadas para o MVP. A conta inicial marcada como master global pode acessar todas as áreas implementadas, sem alterar as permissões das demais contas. Endpoints de RH/Jurídico/Financeiro/Logística ficam indisponíveis até suas histórias. [fonte: PRD, seção 2; `docs/MVP Comercial - Escopo e Fluxo.md`, "Fora da primeira entrega"; esclarecimento do usuário, 2026-11-27]

R4. Menu/navegação, quando existir, deve ser coerente com as mesmas permissões, sem substituir a validação da API. [fonte: backlog, CRM-006; UX, seção 1]

R5. A API reconhece o master global por claim emitida a partir da marca persistida em CRM-005. A exceção master é avaliada em cada policy existente no servidor; departamento/perfil de outras contas e chamadas diretas continuam sujeitos às regras normais. [fonte: CRM-005, R7; esclarecimento do usuário, 2026-11-27]

- AC-1.1 GIVEN usuário sem autenticação WHEN chama endpoint comercial protegido THEN API responde 401.
- AC-1.2 GIVEN Vendedor autenticado WHEN chama endpoint administrativo/RH/Jurídico/Financeiro não permitido THEN API responde 403, ainda que a rota seja chamada diretamente.
- AC-1.3 GIVEN Vendedor autenticado WHEN chama rota comercial permitida THEN API responde conforme comportamento do endpoint.
- AC-1.4 GIVEN Administrativo/Diretoria autenticado WHEN chama operação comercial permitida THEN API autoriza; módulos fora do escopo não passam a existir por causa do perfil.
- AC-1.5 GIVEN token com departamento adulterado, expirado ou sem claim requerido WHEN chama rota protegida THEN API responde 401/403 e não executa a operação.
- AC-1.6 GIVEN usuário VENDAS comum WHEN consulta qualquer cliente/oportunidade comercial THEN acessa a carteira compartilhada.
- AC-1.7 GIVEN usuário VENDAS comum WHEN tenta editar proposta de outro vendedor THEN API responde 403; Gerente Comercial pode editar; perfil ADM só acessa as operações comerciais liberadas.
- AC-1.8 GIVEN conta autenticada marcada como master global WHEN chama qualquer endpoint de uma área implementada protegido por policy THEN a API autoriza; GIVEN conta sem marca master WHEN tenta contornar policy por interface, cabeçalho ou chamada direta THEN as regras existentes continuam valendo.

## Obrigações explícitas

- Casos de borda: sem token; token inválido/expirado; claim ausente/desconhecido; departamento sem policy; chamada direta de rota; autorização para rota inexistente.
- Invariantes: autorização sempre no servidor; claims de departamento são emitidos por autenticação baseada no banco; endpoint não confia no frontend.
- Comportamento existente que não muda: `/api/health` e `/api/ready` permanecem públicos; arquivo estático de login pode ser carregado, mas dados/operações protegidos não são expostos sem autenticação.
- Erros e respostas: 401 para não autenticado; 403 para autenticado sem permissão; respostas não revelam dados de módulo negado.

## Decisões confirmadas

- Departamentos iniciais: VENDAS e ADM; outros departamentos ficam desabilitados até histórias próprias.
- A carteira comercial é compartilhada por todos os usuários VENDAS. Apenas Gerente Comercial pode editar proposta de outro vendedor; ADM recebe acesso às operações comerciais implementadas.
- A política será validada pela API em chamadas diretas; navegação é apenas apresentação.
- Requisitos, design e tarefas foram aprovados em conversa em 2026-11-26; registro Keel mantido pelo Codex.

## Conflitos entre fontes

- PRD, seção 2, dá ao perfil Administrativo/Diretoria acesso a todos os módulos, enquanto o MVP comercial exclui explicitamente módulos administrativos de RH/Jurídico/Financeiro/Logística nesta entrega. A proposta limita o perfil administrativo aos endpoints de negócio efetivamente incluídos no MVP.
- A carteira comercial compartilhada e a exceção de edição de proposta por Gerente Comercial foram confirmadas no escopo do MVP. A implementação deve refletir essa decisão, além das policies por departamento.
- A exceção master global se aplica somente à conta inicial e somente a endpoints existentes; não cria acesso a módulos ainda não implementados nem muda as permissões de outras contas.





