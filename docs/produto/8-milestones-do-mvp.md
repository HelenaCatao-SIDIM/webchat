# Milestones do MVP

Plano de entrega do piloto do Sidinho, derivado da Matriz de Escopo (aba 7) em 09/12/2026 (Especificação v1.0). Cada milestone só contém capacidades do MVP, no limite da matriz. Status: Planejado · Bloqueado · Pronto para construir · Em construção · Entregue.

Prompts para o agente de código: `_build_plan/milestones/<N>-<slug>/prompt.md`.

## Visão geral

| ID | Milestone | Entrega | Repositórios | Depende de | Bloqueios | Status |
|---|---|---|---|---|---|---|
| M1 | Base do webchat | A janela conversa com uma IA simulada, numa página de teste | webchat | — | nenhum | Entregue |
| M2 | SERPIA ligado | Respostas reais da IA do SERP, sem WhatsApp | serpia, webchat | M1 | nenhum | Entregue |
| M3 | Bolinha no SINC | Liberação no SINC Admin e bolinha com X no ERP abrindo a janela | sinc, webchat | M1 | nenhum | Entregue |
| M4 | Administração | Login da plataforma, lista de conversas e o caminho da IA | sinc, webchat | M1 | nenhum | Entregue |
| M5 | Abre no erro | A bolinha oferece explicar o erro da tela do SERP | sinc, webchat | M3 | QA-002 | Bloqueado |
| M6 | Implantação e piloto | No servidor, ligado para um cliente do SERP | webchat, sinc, serpia | M2, M3, M4, M5 | nenhum (QA-001 decidida) | Em construção |

M2, M3 e M4 dependem só do M1 e podem ser feitos em qualquer ordem; a ordem da tabela é a recomendada.

## M1 — Base do webchat

Entrega: numa página de teste do webchat (só em desenvolvimento), que faz o papel do ERP com o `sinc.js`, a pessoa abre a janela, pergunta, vê "digitando…", recebe a resposta de uma IA simulada, avalia, recarrega a página e encontra a conversa. Respostas simuladas de "precisa de pessoa", lenta e com erro mostram os textos certos.

Capacidades (aba 7): 2. Conversar com o Sidinho (MVP); Avaliar a resposta (MVP); Quando não resolve (MVP básico); Falha e limites (MVP). 1. Chave geral (MVP). 3. Contrato e caminho da IA (MVP), com IA simulada.

Regras: RN-BO-02; RN-CV-01 a RN-CV-11 e RN-CV-13; RN-IA-01 a RN-IA-05.

Decisões técnicas: ADR-002, ADR-004 (conferência do passe; na página de teste o passe é gerado com um segredo de desenvolvimento), ADR-005 (lado da janela), ADR-006, ADR-007 (IA simulada no contrato), ADR-009.

Telas: janela do cliente (`/janela`); página de teste que simula o ERP (só em desenvolvimento).

Fora deste milestone: o SERPIA de verdade (M2); a bolinha e a rota do passe no SINC (M3); login e administração (M4); conversa aberta pelo erro, RN-CV-12 (M5); implantação (M6).

Bloqueios: nenhum.

Status: Entregue em 09/12/2026. Registro: `_build_plan/milestones/1-base-do-webchat/milestone-log.md`.

Pronto quando:
- `dotnet build` e `dotnet test` verdes; as migrações criam o banco do zero.
- Na página de teste: a janela abre com a saudação; a pergunta aparece na hora, a caixa fica bloqueada e o "digitando…" aparece; depois de 20 segundos de uma IA simulada lenta, aparece o texto de demora; a resposta chega e tem "Isso ajudou?".
- Fechar a janela no meio da espera e abrir de novo mostra a resposta.
- Resposta simulada com "precisa de pessoa" mostra a orientação e o encaminhamento, sem avaliação no encaminhamento; IA simulada com erro mostra a falha e "Tentar de novo" funciona.
- Mensagem acima do limite e excesso de perguntas são recusados com o texto certo.
- Passe inválido, vencido ou de sistema sem IA é recusado; a chave geral desligada mostra o texto de indisponível.
- Duas pessoas diferentes na página de teste não veem a conversa uma da outra.
- "Nova conversa" encerra a atual; os eventos `aberta`, `pergunta_enviada`, `ia_respondeu`, `ia_falhou`, `precisa_de_pessoa`, `avaliada` e `encerrada` são gravados.
- Nenhum texto de conversa aparece no log.

## M2 — SERPIA ligado

Entrega: na página de teste do M1, as perguntas sobre o SERP são respondidas pelo SERPIA, com o caminho da IA guardado. Quando o SERPIA não resolve, a janela mostra o encaminhamento do webchat, nunca o WhatsApp.

Capacidades (aba 7): 3. IA por sistema (MVP básico, só SERP); Contrato e caminho da IA (MVP).

Regras: RN-IA-01 a RN-IA-05; RN-CV-08; RN-CV-09.

Decisões técnicas: ADR-007 (mudanças no SERPIA, itens 1 a 6).

Telas: nenhuma nova.

Fora deste milestone: o SERPIA em produção (M6); o `contexto` com erro e tela (usado no M5).

Bloqueios: nenhum. Para rodar o SERPIA localmente: uma cópia do código do SERP e a chave do modelo.

Status: Entregue em 09/12/2026, nos repositórios `webchat` e `serpia`. Verificado com o SERPIA e o modelo de verdade sobre um projeto de exemplo; falta repetir a verificação com o código do SERP antes do piloto. Registro: `_build_plan/milestones/2-serpia-ligado/milestone-log.md`.

Pronto quando:
- O SERPIA compila e passa nos testes a partir de um clone limpo do repositório `serpia`.
- O `/api/chat` do SERPIA recusa chamada sem a credencial do webchat.
- Pergunta de navegação na janela recebe a resposta do SERPIA; o resultado guardado tem classificação, confiança, passos, evidências e métricas.
- Mensagem com xingamento e pedido de atendente chegam com "precisa de pessoa" e o motivo; a janela mostra o encaminhamento do webchat; nenhum texto cita WhatsApp ou telefone.
- Com o SERPIA desligado, a janela mostra a falha e "Tentar de novo".

## M3 — Bolinha no SINC

Entrega: no ERP de demonstração do SINC (`/demo/host`), com o cliente liberado no SINC Admin, a bolinha do Sidinho aparece acima do lugar da bolinha do Fortics, abre a janela do webchat e a conversa funciona. O X esconde a bolinha até recarregar.

Capacidades (aba 7): 1. Liberar por sistema e cliente (MVP); Bolinha com X (MVP).

Regras: RN-BO-01 e RN-BO-03 a RN-BO-08; RN-CV-01.

Decisões técnicas: ADR-004 (rota do passe e segredo no SINC), ADR-005.

No SINC: liberação por sistema e por cliente e distância da bolinha por sistema, no Admin, com log de atividades; o Sidinho liberado na resposta de uma consulta que o painel já faz ao abrir; rota `POST /api/v1/chat/passe`; bolinha, X e quadro no `sinc.js` (o quadro com `allow="clipboard-write"`, para o "Copiar resumo", ADR-011), sem dependências novas, com o tamanho do `sinc.js` medido antes e depois; documentação do SINC atualizada (Especificação, Arquitetura com a rota, ADR, Changelog).

No webchat: `/janela` aceita ser aberta em quadro por páginas `https`; a janela pede passe novo ao `sinc.js` antes de vencer.

Telas: SINC Admin, liberação do Sidinho; bolinha no ERP.

Fora deste milestone: balão do erro (M5); permissões e administração (M4).

Bloqueios: nenhum.

Status: Entregue em 09/12/2026, no repositório `sinc` (o webchat não precisou de código novo). Verificado no ERP de demonstração do SINC com o webchat e a IA simulada; no SINC, as regras ficaram na Especificação v7.0 e v7.1 dele (5.4) e a decisão técnica no ADR-040 dele. Não verificados: a conversa na administração (M4) e a bolinha no SERP de um cliente (M6). Registro: `_build_plan/milestones/3-bolinha-no-sinc/milestone-log.md`.

Pronto quando:
- Cliente sem liberação: a bolinha não aparece e a rota do passe recusa.
- Cliente liberado: a bolinha aparece na altura configurada; clicar abre a janela; a conversa funciona com a IA simulada ou o SERPIA.
- O X esconde a bolinha e a janela; recarregar a página traz a bolinha de volta com a conversa aberta.
- Com o webchat desligado, o painel do SINC continua conectado, o contador do sino não muda e a janela mostra o texto de indisponível.
- Nenhuma requisição ao webchat acontece antes do clique; nenhuma consulta nova roda em segundo plano.
- Ligar e desligar aparecem no log de atividades do SINC.
- No encaminhamento, "Copiar resumo" copia dentro do ERP, e "Enviar pelo WhatsApp" abre o WhatsApp do suporte em outra aba (RN-CV-08).

## M4 — Administração

Entrega: a equipe da SIDIM entra no webchat com o e-mail e a senha do SINC, vê a lista de conversas com os indicadores do piloto e abre uma conversa com o caminho da IA em cada resposta.

Capacidades (aba 7): 4. Login e permissões da plataforma (MVP); Lista de conversas com indicadores (MVP); Detalhe com o caminho da IA (MVP).

Regras: RN-AD-01 a RN-AD-07.

Decisões técnicas: ADR-003; ADR-011 (o suporte chega à conversa pelo protocolo do resumo).

No SINC: migração aditiva da plataforma aceitando o produto `webchat` em `permissions`; `PermissoesDoWebchatNaPlataforma` e a tarefa no `bin/deploy`; documentação do SINC atualizada.

No webchat: contexto da plataforma (só leitura, mais o catálogo); login; cookie; permissão conferida a cada requisição; catálogo gravado na publicação; lista, filtros, busca pelo protocolo, indicadores e detalhe.

Telas: login; lista de conversas com indicadores e filtros; detalhe da conversa com o caminho da IA.

Fora deste milestone: editar ou apagar conversas; exportar; tela do atendente (fase 2).

Bloqueios: nenhum.

Pronto quando:
- Usuário com `webchat.conversas` entra; usuário sem nenhuma permissão do webchat é recusado no login; usuário inativo não entra.
- Revogar a permissão no SINC Admin faz a próxima página do webchat recusar o acesso.
- O Administrador entra sem precisar de linha em `role_permissions`.
- A lista mostra as conversas de teste com os nomes de sistema, cliente e pessoa da plataforma; os filtros e os indicadores batem com as conversas de teste; o protocolo de um resumo enviado ao suporte leva à conversa.
- O detalhe mostra as mensagens e, em cada resposta, classificação, confiança, motivo, passos, evidências, tempo, tokens e custo.
- O usuário de banco do webchat não consegue gravar em `users` nem ler `sessions` (teste no banco).

Status: Entregue em 10/12/2026, nos repositórios `sinc` e `webchat`. Verificado com o SINC e o webchat rodando juntos: login com um usuário do SINC, permissão retirada no SINC Admin e o webchat recusando a próxima página; no SINC, a decisão técnica ficou no ADR-041 dele e as regras na Especificação v7.2 dele. Não verificado: a administração atrás do nginx, em produção (M6). Registro: `_build_plan/milestones/4-administracao/milestone-log.md`.

## M5 — Abre no erro

Entrega: no SERP (e na página de demonstração do SINC imitando o SERP), quando aparece um erro na tela, a bolinha mostra "Apareceu um erro nesta tela. Quer que eu te explique?". "Explicar" abre a janela com o erro e o Sidinho explica.

Capacidades (aba 7): 1. Abertura no erro (MVP básico, só SERP); 2. Conversa aberta pelo erro (MVP básico).

Regras: RN-BO-09 a RN-BO-11; RN-CV-12; RN-IA-02 (contexto com erro e tela).

Decisões técnicas: ADR-008 (no SINC, registrar o ADR correspondente).

Telas: balão do erro na bolinha; oferta dentro da janela aberta.

Fora deste milestone: detecção no SE, SCA e Saúde.

Bloqueios: QA-002 (como o SERP mostra os erros). Sem ela, construir a observação e o balão com as regras do SERP isoladas num lugar só e sinalizar no milestone-log.

Pronto quando:
- Erro no formato do SERP faz o balão aparecer, também com a bolinha escondida pelo X.
- "Explicar" abre a janela com a mensagem "Apareceu este erro na tela: …" e a resposta do Sidinho; a conversa fica com origem `erro_na_tela`, a área da tela e o texto do erro.
- Fechar o balão e repetir o erro faz o balão aparecer de novo; o mesmo erro na tela não gera dois balões.
- Com a janela aberta, a oferta aparece dentro dela.
- Um teste confirma que nenhum outro texto da página sai do `sinc.js`.

## M6 — Implantação e piloto

Entrega: em produção, com um cliente do SERP liberado no SINC Admin, a bolinha do Sidinho aparece no SERP desse cliente e responde com o SERPIA; a equipe acompanha pela administração.

Capacidades (aba 7): 6. Implantação no servidor (MVP).

Decisões técnicas: ADR-010, ADR-012.

Pré-requisitos (fora do código): DNS de `webchat.sidim.com.br`; .NET 8 no servidor; usuário de banco `webchat` criado à mão; segredo do passe no SINC e no webchat; credencial do webchat para o SERPIA; chave do modelo no SERPIA; acesso do servidor do SERPIA ao código do SERP.

Bloqueios: nenhum. QA-001 decidida em 10/12/2026 (ADR-012).

Pronto quando:
- `webchat-web` sobe pelo systemd como `webchat`, em `127.0.0.1:3200`, atrás do nginx, com certificado válido.
- O `bin/deploy` do webchat publica, roda as migrações e grava o catálogo; o do SINC aplica as permissões do webchat na plataforma.
- O backup noturno inclui `webchat_production`.
- O SERPIA responde só ao webchat.
- Com a chave geral ligada e um cliente liberado: a bolinha aparece no SERP desse cliente, a conversa funciona e aparece na administração; outro cliente não vê a bolinha.

Status: Em construção. Em 10/12/2026 ficou pronta a implantação, nos repositórios `webchat` e `serpia`: `bin/deploy`, `bin/voltar`, os modelos em `deploy/` e o passo a passo em `deploy/README.md` do webchat. Ela foi ensaiada numa máquina sem systemd. Falta a Helena (ou a equipe) rodar o passo a passo no servidor e ligar o piloto. O M5 não foi construído (QA-002): o piloto começa sem a abertura no erro. Registro: `_build_plan/milestones/6-implantacao-e-piloto/milestone-log.md`.

## Histórico do plano

| Data | O que mudou |
|---|---|
| 09/12/2026 | Plano inicial com 6 milestones, escolhido pela Helena |
| 09/12/2026 | Depois do M2: textos revisados e resumo para o suporte com o WhatsApp (ADR-011). O M3 ganha `allow="clipboard-write"` no quadro do `sinc.js`; o M4, a busca pelo protocolo. |
| 09/12/2026 | M3 entregue. Dos critérios do M3, a conversa na administração fica para o M4 e a bolinha no SERP de um cliente, para o M6. |
| 10/12/2026 | M4 entregue. O M6 ganha: `ConnectionStrings__Plataforma` no ambiente do `webchat-web` (o serviço não sobe sem ela em produção) e a conferência da estrutura da plataforma no `bin/deploy` do webchat (ADR-003). |
| 10/12/2026 | QA-001 decidida (ADR-012): SERPIA no servidor do SINC. M6 começado antes do M5, a pedido da Helena: o piloto começa sem a abertura no erro. |
