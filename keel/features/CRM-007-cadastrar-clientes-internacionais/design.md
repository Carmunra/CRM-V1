# Design - CRM-007

Gatilho: novo contrato de API, tabela e dados comerciais; alteração de permissões e telas. Requisitos: `requirements.md`.

## Abordagem proposta

Adicionar o cadastro como domínio comercial na API ASP.NET Core existente, com persistência EF Core/Npgsql e tela simples no `wwwroot`. Os handlers chamam serviços de aplicação; validação, regras de tipo/status e autorização ficam no servidor. Clientes são listados e editáveis por qualquer usuário da policy VENDAS e pela conta inicial master global, cuja exceção vem de CRM-006. Outras contas mantêm as permissões já aprovadas.

Proposta aprovada de persistência: tabela `comercial.clientes`, UUID, nome da empresa, contato principal (nome/e-mail/telefone), Instagram, site, seguidores e data de atualização, categoria de fornecedor, status Lead/Cliente, país/Tax ID/endereços opcionais, responsável vinculado a `core.usuarios`, criado/atualizado em. Não haverá unicidade de e-mail/Instagram/empresa. A categoria e o status serão enums de domínio validados no servidor e restrições compatíveis no banco. O schema `comercial` mantém os dados da área separado do schema `core`.

Modelo aprovado: um contato principal por cliente, alinhado aos campos singulares do DER. Múltiplos contatos poderão ser tratados em história posterior usando tabela separada `comercial.cliente_contatos`.

Para alteração de status Lead → Cliente, manter o mesmo registro e UUID; registrar alteração em auditoria append-only já estruturada em CRM-003, sem apagar interações/propostas. O critério do usuário para conversão é confirmação do primeiro pedido. Nesta fase não existe integração de pedido, então a tela oferece alteração manual até decisão diferente.

## Arquivos, contrato e dados

| Arquivo | Mudança | Reuso ou limite |
| --- | --- | --- |
| `src/Renaissance.Api/Data/` | Entidade, enum/validação e configuração EF Core de cliente | Responsável FK para `core.usuarios`; campos pessoais mínimos |
| `src/Renaissance.Api/Migrations/` | Migration para schema/tabela, índices e restrições acordados | Sem seed de clientes reais |
| `src/Renaissance.Api/Auth/` | Policy VENDAS nas rotas; extensão da autorização existente | Leitura compartilhada; edição pendente de confirmação |
| `src/Renaissance.Api/Clients/` | Serviço e endpoints de listagem, detalhe, criação e edição/status | Sem lógica de negócio dentro de handlers |
| `src/Renaissance.Api/wwwroot/` | Diretório e formulário de cliente integrado ao login | HTML/JS existente, sem framework novo |
| `src/Renaissance.Api.Tests/` | Testes de validação, policy, persistência e auditoria | PostgreSQL real necessário para migration/constraints |
| `README.md` | Instruções de migration e uso somente após execução verificada | Não declarar comandos não executados |

Contrato HTTP proposto:

- `GET /api/clients` lista clientes acessíveis a VENDAS e ao master global.
- `GET /api/clients/{id}` consulta um cliente.
- `POST /api/clients` cria cadastro e define responsável informado.
- `PUT /api/clients/{id}` atualiza os campos editáveis após definição da policy.
- Alteração para Cliente poderá usar `PUT` com campo de status, com evento de auditoria; endpoint específico só será usado se a confirmação exigir etapa protegida.

## Alternativas e consequências

| Opção | Vantagem | Custo ou risco | Proposta |
| --- | --- | --- | --- |
| Um contato principal embutido no cliente | Menos tabelas e fluxo menor para iniciar | Não atende empresas com vários contatos | Aprovado para o MVP |
| Tabela de contatos separada | Suporta múltiplos contatos e evolução | Mais telas, validações e vínculo de oportunidade a contato | Adiar para história futura |
| Schema `comercial` | Mantém domínio isolado do schema `core` sugerido no stack | Migration deve criar schema e EF requer mapeamento explícito | Aprovado |
| Campos fiscais/endereço opcionais | Permite cadastrar lead sem dados de faturamento | Exige completar antes de documentos comerciais futuros | Aprovado pelo usuário |

## Segurança, auditoria e migração

- Exigir identidade e policy VENDAS ou master global nas rotas de cliente; ignorar IDs de ator/responsável não validados.
- Validar se o responsável informado existe e está ativo; qualquer usuário VENDAS pode atribuir ou atualizar o responsável.
- Rejeitar categoria fora da lista, seguidores negativos e dados obrigatórios vazios; tamanho máximo e formato de URLs/e-mail serão definidos no contrato aprovado.
- Auditoria registra ator, entidade, ID, ação, estado anterior/novo e horário; nunca inclui senha, token ou dados fora do cadastro alterado.
- Migration aditiva; não renomear nem remover tabelas existentes; não aplicar automaticamente em produção.
- Arquivos/testes não devem inserir dados comerciais reais.

## Decisões confirmadas

- Dados em `comercial.clientes`; um contato principal; dados fiscais/endereço opcionais.
- Qualquer usuário VENDAS consulta e edita a carteira; conversão Lead → Cliente é manual após o primeiro pedido confirmado.
- Decisões confirmadas pelo usuário em 2026-11-27.
