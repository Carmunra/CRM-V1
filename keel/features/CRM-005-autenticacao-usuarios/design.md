# Design - CRM-005

Gatilho: segurança, identidade, credenciais, sessão e administração de contas.
Requisitos: `requirements.md`

## Abordagem proposta

Reutilizar `core.usuarios` e a entidade `User` existentes. Adicionar o campo persistido `perfil` e migration para diferenciar Gerente Comercial sem misturá-lo ao departamento. Adicionar serviço de autenticação fora dos handlers, verificação de hash de senha e emissão de JWT assinado com chave fornecida por configuração segura do ambiente. A API rejeita inicialização sem configuração criptográfica válida. Login não distingue usuário ausente, senha incorreta e conta inativa. A primeira conta ADM é criada por comando local somente quando o banco ainda não contém usuários; comando usa transação e solicita a senha sem eco. Somente ADM autenticado pode administrar contas. Os departamentos ativos são `VENDAS` e `ADM`. O JWT é entregue em cookie HttpOnly com proteção CSRF e expiração de 8 horas; a API consulta o status ativo da conta nas requisições autenticadas.

Não semear usuários de demonstração nem colocar segredo de assinatura no repositório. A gestão de contas será uma API administrativa para ADM; não inclui tela de administração nesta história.

## Arquivos, contratos e dados

| Arquivo | Mudança | Reuso ou limite |
| --- | --- | --- |
| `src/Renaissance.Api/Program.cs` | Configurar autenticação JWT, middleware e rota de login | Preservar `/api/health`, `/api/ready` e fallback estático |
| `src/Renaissance.Api/Auth/` | Serviço de autenticação, validação, emissão de credencial e bootstrap CLI | Lógica fora de handlers |
| `src/Renaissance.Api/Data/` e `src/Renaissance.Api/Migrations/` | Perfil persistido de usuário e migration | Preservar departamento e senha_hash |
| `src/Renaissance.Api/Renaissance.Api.csproj` | Dependência de autenticação JWT se não disponível no shared framework | Versão compatível com .NET 10; confirmar na implementação |
| `src/Renaissance.Api/appsettings*.json` | Nomes de configuração sem segredo real | Segredo por ambiente/secret store |
| `src/Renaissance.Api.Tests/` | Testes de login válido/inválido/inativo e configuração | Sem banco real quando teste unitário for suficiente; integração para persistência |
| `README.md` | Configuração local segura e procedimento de bootstrap aprovado | Sem senha/segredo de exemplo utilizável |

## Alternativas e consequências

| Opção | Vantagem | Custo ou risco | Decisão |
| --- | --- | --- | --- |
| JWT conforme stack proposto | Compatível com direção documentada e autorização por claims | Exige chave, expiração, revogação e transporte de sessão definidos | Proposta, pendente de aprovação |
| Cookie de sessão opaco | Revogação central simples | Mais estado no servidor e mudança de direção documental | Não escolhido sem decisão explícita |
| JWT no cookie HttpOnly | Reduz exposição a scripts | Requer proteção CSRF e decisão de SameSite/origem | Alternativa de transporte a decidir |
| JWT bearer no cliente | Compatível com API REST | Armazenamento no navegador e revogação exigem decisão | Alternativa de transporte a decidir |

## Segurança, migração e observabilidade

- Adicionar `IsGlobalMaster` persistido em `core.usuarios`; atribuir somente à primeira conta do bootstrap. A migration promove a conta ADM mais antiga existente apenas quando ainda não há master, cobrindo a conta local já criada. APIs comuns de gestão não aceitam nem alteram essa marca; garantir unicidade.
- Emitir claim de master somente a partir do campo persistido após autenticação. Usuários criados depois continuam com a marca falsa e as permissões já aprovadas.
- Reutilizar `senha_hash`; adicionar `perfil` por migration versionada; não armazenar segredo de assinatura no banco de configuração versionado.
- Resposta de falha de login uniforme; rate limiting/brute-force policy não faz parte deste recorte inicial.
- Não registrar senha, token completo, chave ou hash.
- Testar conta ativa/inativa, credencial errada, token inválido/expirado e chave ausente.
- Reutilizar `senha_hash`, `departamento` e `ativo` existentes; validar formato de hash e enumeração dos departamentos nos testes. Registrar criação e desativação de contas na auditoria existente.





