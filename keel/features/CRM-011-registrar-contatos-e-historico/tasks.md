# Tarefas - CRM-011

Requisitos: `requirements.md` — Design: `design.md`. Status: rascunho; aprovações pendentes.

## T1 - Persistência append-only

Covers: R1-R2, R4 / AC-1.1, AC-1.3. Files: `Data/`, `Migrations/`, testes.
Test first: FK/canal, update/delete recusados, leitura com novo contexto.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`; script EF.
Done when: registro só insere e consulta. Depends on CRM-008/009 e decisões abertas.

## T2 - API e timeline

Covers: R1-R4 / AC-1.1 a AC-1.4. Files: `Opportunities/`, `wwwroot/index.html`, testes.
Test first: 401/403, payload inválido, criação e GET de timeline.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1`; build da solução.
Done when: contato aparece após reload com autoria/data e sem edição. Depends on T1.

## Progresso e convergência

### T1 - Persistencia append-only

Status: implementada; migration criada, PostgreSQL real ainda nao aplicado.
RED: build de testes falhou nos simbolos de interacao/conjunto ainda ausentes.
GREEN: build Release passou; harness in-process validou mapeamento de comercial.oportunidade_interacoes, seis canais, FK restritivas, autoria/etapa/texto/data, releitura em novo contexto e rejeicao de update/delete.
Migration AddOpportunityInteractions: tabela, checks de canal/texto, FKs restritivas e indice (oportunidade_id, criado_em, id). has-pending-model-changes reportou snapshot alinhado.
Review: interacao e insert-only no CrmDbContext; limite documentado de 4.000 caracteres, consistente com os feedbacks de pausa/encerramento. VSTest oficial e PostgreSQL real seguem pendentes; NU1900 registra indisponibilidade da auditoria NuGet.

### T2 - API e timeline

Status: implementada.
RED: GET de timeline sem rota respondia a pagina publica (200), sem proteger o recurso. Teste de autorizacao reproduziu o resultado.
GREEN: build Release passou. Harness in-process validou 401 sem sessao e 403 para Admin; contato Email e WhatsApp aceitos; canal invalido e texto acima de 4.000 rejeitados sem gravacao; timeline combinada ordenada com autoria e etapa do momento; reload da timeline preservou os contatos; encerramento aparece com motivo e impede novo contato.
UI: cards ativos, pausados, ganhos e encerrados abrem detalhes. Formulario de canal/texto fica oculto em oportunidades terminais. Timeline usa textContent e mostra contato, autor, data/hora, etapa, transicoes, feedback de pausa/encerramento, follow-up e motivo. Assercoes da pagina e node --check passaram.
Review: usuario/horario/etapa vem da sessao e do servidor; rotas tem policy Sales; inserts sao append-only e a timeline ordena por hora e ID para desempate. Teste oficial VSTest e PostgreSQL real ainda nao rodaram; harness in-process confirmou comportamento. NU1900: auditoria NuGet sem acesso ao nuget.org.