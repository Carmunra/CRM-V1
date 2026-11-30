# Tarefas - CRM-012

Requisitos: `requirements.md` — Design: `design.md`. Status: rascunho; aprovações pendentes.

## T1 - Consultas API e detalhe

Covers: R1-R3 / AC-1.1 a AC-1.4. Files: `Opportunities/`, testes.
Test first: filtros isolados/combinados, inválidos, autorização e detalhe da timeline.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`.
Done when: consulta corresponde ao banco e escopo autorizado. Depends on CRM-008-011 e decisões abertas.

## T2 - Painel e recarga

Covers: R2-R4 / AC-1.2, AC-1.4. Files: `wwwroot/index.html`, testes.
Test first: filtro, abrir detalhe, recarregar e consultar histórico.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`; `dotnet build Renaissance.Crm.sln --no-restore -m:1`.
Done when: card, detalhe e timeline permanecem coerentes após reload.

## Progresso e convergência

### T1 - Consultas API e detalhe

Status: implementada; sem migration/schema novo.
RED: busca com filtros ainda nao tinha rota e devolvia HTML. Teste reproduziu a resposta nao JSON.
GREEN: build Release passou. Harness in-process validou filtro por cliente, pais parcial sem diferenciar caixa, intervalo de criacao UTC, etapa, pagina 1/2, total, datas invertidas, etapa desconhecida, pagina menor que 1 e tamanho acima de 100. Acesso anonimo/Admin foi rejeitado; detalhe e timeline recarregados refletem contato e encerramento persistidos.
Review: policy Sales compartilhada; pagina padrao 50, maximo 100; datas inclusivas por dia UTC; ordenacao por criacao desc e ID para desempate. Nenhuma migration foi necessaria.

### T2 - Painel e recarga

Status: implementada.
UI: filtros de cliente/pais/data/etapa, limpar e controles de pagina anterior/proxima. Detalhes reabrem o GET de oportunidade e timeline; exibem etapa, responsavel, contatos, historico de estado, follow-up e motivo. Feedback usa textContent. Assercoes estaticas da pagina e node --check passaram.
Review: API e fonte oficial; apos salvar interacao/estado, tela recarrega a busca/timeline. VSTest oficial foi iniciado pelo README: build e discovery passaram, mas nenhum caso iniciou em cerca de um minuto; execucao interrompida sem resultado. PostgreSQL real nao foi aplicado. Harness direto passou os casos HTTP. NU1900 indica auditoria NuGet sem acesso a nuget.org.