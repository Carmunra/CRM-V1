# Design - CRM-006

Gatilho: segurança e política de autorização da API.
Requisitos: `requirements.md`

## Abordagem proposta

Exceção master: a conta inicial marcada no banco é aceita por todas as policies existentes. O claim vem exclusivamente do serviço de sessão; manter 401 para anônimo, CSRF, validação de conta ativa e todas as restrições aplicadas às demais contas. Isso não cria acesso a módulos sem implementação.

Configurar authorization policies ASP.NET Core por departamento e perfil e aplicar `RequireAuthorization` às rotas protegidas. A identidade e o departamento devem vir do token validado em CRM-005, assinado a partir do registro do usuário. Nenhum dado de negócio será retornado por rota comercial sem política explícita. Para rotas de módulos ainda não implementados, não criar stubs com dados; os testes verificam que rotas protegidas existentes não aceitam chamadas anônimas e que as policies negam departamento indevido.

O corte habilita `VENDAS` e `ADM` somente para funcionalidades comerciais do MVP. Usuários VENDAS compartilham carteira; apenas perfil Gerente Comercial pode editar proposta de outro vendedor. O perfil é persistido separadamente do departamento via migration versionada do CRM-005. Menus são reflexão de experiência e não fronteira de segurança.

## Arquivos, contratos e dados

| Arquivo | Mudança | Reuso ou limite |
| --- | --- | --- |
| `src/Renaissance.Api/Program.cs` | Registrar autorização e proteger endpoints conforme policy | Preservar health/readiness públicas |
| `src/Renaissance.Api/Auth/` | Constantes/policies e auxiliares de policy | Separar da lógica de endpoint |
| `src/Renaissance.Api.Tests/` | Testes integração 401/403/permitido e bypass direto | Usar tokens de teste sem chaves de produção |
| `src/Renaissance.Api/wwwroot/` | Ajustar navegação somente se houver tela implementada | UI nunca substitui a policy |
| `README.md` | Documentar perfis e como executar testes | Atualizar após decisões e execução |

## Alternativas e consequências

| Opção | Vantagem | Custo ou risco | Decisão |
| --- | --- | --- | --- |
| Policies por departamento no servidor | Alinha ao PRD e é fácil testar por API | Políticas precisam crescer junto com módulos | Recomendada |
| Ocultar apenas menus | Simples para interface | Endpoints continuam acessíveis diretamente | Rejeitada pelas regras de segurança do produto |
| Permissão por usuário/registro desde já | Controle mais granular | A carteira e exceções ainda não foram decididas | Adiar até decisão de escopo |

## Segurança, migração e observabilidade

- Fazer cada policy existente aceitar a claim de master global somente quando emitida pelo serviço de sessão com base no campo persistido da conta. A exceção vale para endpoints existentes; manter autenticação obrigatória, proteção CSRF e status ativo. Não criar endpoints nem acesso para módulos futuros.
- Testes usam acesso direto HTTP e avaliação das policies, sem depender da UI.
- Não aceitar nome de departamento de query/header/corpo como substituição de claim validado.
- Checar todas as rotas públicas e protegidas, incluindo fallback e endpoints de saúde.
- Respostas negadas não devem revelar dados nem stack trace.
- Autorização por departamento não resolve isolamento de linhas por vendedor nem multiempresa; esses limites devem permanecer explícitos.



