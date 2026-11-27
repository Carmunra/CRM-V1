# Design — CRM-003/004

Gatilho: mudança de persistência, dependências, estrutura da aplicação e auditoria.
Requisitos: `requirements.md`

## Abordagem proposta

Continuar a aplicação ASP.NET Core existente em .NET 10 como um único processo local que serve a tela estática e a API. Usar PostgreSQL 16 pelo serviço `database` já existente no Compose. Adicionar EF Core com provider Npgsql e migrations versionadas para evolução do banco. Nesta fatia, manter a UI mínima já existente; o objetivo é provar inicialização, conectividade e persistência, não construir telas comerciais.

Decisão de arquitetura registrada em 2026-11-26: usar o schema `core` para `usuarios`, `configuracoes_empresa` e `logs_auditoria`, conforme a separação lógica sugerida pelo stack. `usuarios` terá e-mail único; `logs_auditoria.usuario_id` será nullable até CRM-005 introduzir identidade autenticada. Acesso de escrita à auditoria será somente inserção na abstração da aplicação. O banco não será anunciado como inviolável contra acesso administrativo direto.

Adicionar endpoint de prontidão separado da rota atual `/api/health`. A prontidão executa uma consulta curta ao banco e responde não-2xx se a conexão falhar. Configuração de banco vem de configuração local/variável de ambiente; valores de desenvolvimento existentes no Compose seguem exclusivos ao ambiente local. README documenta iniciar/parar, aplicar migrations e comandos de build/teste usados na implementação.

Não adicionar autenticação, autorização, seed de administrador, Redis, serviço Python, Next.js ou armazenamento externo nesta fatia. A camada de auditoria é fundação estrutural; eventos de negócio serão integrados quando houver operações de escrita em histórias posteriores.

## Arquivos, contratos e dados

| Arquivo | Mudança | Reuso ou limite |
| --- | --- | --- |
| `src/Renaissance.Api/Renaissance.Api.csproj` | Dependências EF Core, Design e Npgsql compatíveis com .NET 10 | Preserva o projeto e target atual; versões serão travadas após validação de compatibilidade |
| `src/Renaissance.Api/Program.cs` | Configurar DbContext e endpoint de readiness | Preservar `/api/health` e serving estático |
| `src/Renaissance.Api/appsettings*.json` | Configuração sem segredo real; string de conexão local substituível por env var | Nunca adicionar credenciais de produção |
| `src/Renaissance.Api/Data/` | DbContext, entidades iniciais e acesso append-only à auditoria | Apenas Bloco A do DER |
| `src/Renaissance.Api/Migrations/` | Migration inicial versionada | Aplicação por ferramenta EF, sem alteração manual |
| `.config/dotnet-tools.json` | Manifesto local da ferramenta `dotnet-ef` | Permite restaurar a mesma ferramenta no clone |
| `docker-compose.yml` | Manter Postgres 16; ajustar healthcheck/config só se necessário | Não descartar volume persistente automaticamente |
| `README.md` | Passos de start/stop, migrations e comandos verificados | Atualizar apenas após executar os comandos na implementação |
| `tests/` ou `src/Renaissance.Api.Tests/` | Testes de readiness, mapeamento/migração e append-only | Definir estrutura mínima compatível com a solução existente |

## Alternativas e consequências

| Opção | Vantagem | Custo ou risco | Decisão proposta |
| --- | --- | --- | --- |
| Aproveitar ASP.NET Core .NET 10 existente | Menos retrabalho, runtime já usado pelo scaffold, caminho curto para rodar | Diverge do .NET 8 e Next.js propostos no stack; .NET 10 tem ciclo de suporte diferente | Recomendada para este MVP, requer confirmação explícita |
| Recriar desde já Next.js + API .NET 8 | Alinha diretamente com stack documental | Maior número de projetos/dependências e reestruturação da base existente antes de qualquer função comercial | Não escolhida nesta história sem pedido explícito |
| EF Core + Npgsql migrations | Modelo/migrações em código C#, fácil integrar com API e reproduzir banco vazio | Introduz dependências e exige manter migrations | Recomendada para persistência inicial |
| SQL manual/versionado | Menos abstração e compatível com PostgreSQL | Mais trabalho de sincronização de modelo e execução manual | Não escolhida |
| Schema `core` | Reflete fronteira lógica no stack | Adiciona configuração de schema/migrations | Recomendada; `public` é alternativa simples para MVP |

## Segurança, migração e observabilidade

- Manter credenciais locais de Compose como desenvolvimento somente; suportar sobrescrita por variável de ambiente e não imprimir connection string.
- Chaves estrangeiras e unicidade devem existir no PostgreSQL, não só em validações de aplicação.
- Não executar automaticamente migration destrutiva nem apagar volume em `docker compose down`.
- Auditoria recebe autor quando conhecido; operação sem identidade ainda não deve escrever eventos de negócio. Sem autenticação nesta história, não criar usuário administrador embutido.
- Logar apenas estado da conexão/migration, sem segredos ou payloads de auditoria completos.

## Decisões confirmadas

1. Continuar com .NET 10 e UI estática servida pela API nesta base.
2. Usar `core` como schema inicial.
3. Criar a estrutura append-only de auditoria e integrar eventos reais nas histórias que criarem dados e identidade.
