# Questões em aberto

O que ainda falta decidir. Quando uma questão é decidida, a decisão vai para a Especificação (comportamento) ou para um ADR (técnica), e o status vira Decidida com o destino.

## Registro

| ID | Questão | Tipo | Bloqueia | Vai morar em | Status |
|---|---|---|---|---|---|
| QA-001 | Onde roda o SERPIA em produção: no servidor do SINC (só em `127.0.0.1`) ou em outro servidor (atrás de HTTPS)? Inclui a memória que ele usa com o código do SERP carregado e o acesso do servidor ao Azure DevOps para atualizar o código do SERP. | Técnica | M6 | ADR-012 | Decidida em 10/12/2026: no servidor do SINC, só em `127.0.0.1`, sem o painel (ADR-012) |
| QA-002 | Como o SERP mostra os erros na tela (onde aparecem, que elemento, exemplos de texto), para o `sinc.js` reconhecer. | Produto / Técnica | M5 | Especificação 4.3 e ADR-008 (nota) | Aberta |
| QA-003 | Textos do Sidinho. Em 09/12/2026 a Helena revisou a saudação, os encaminhamentos, a falha, o indisponível, a demora, os limites e as recusas (Especificação 5.7 e RN-CV-08). Faltam a oferta no erro e a mensagem da pessoa ao explicar (M5) e os textos do resumo para o suporte, propostos na construção. | Produto | Nada (ajustável na configuração) | Especificação 5.7 | Aberta |
| QA-004 | Limites do piloto: tamanho da mensagem (proposta 1.000 caracteres), perguntas por hora (20), inatividade até encerrar (60 minutos), mensagens de histórico enviadas à IA (10), chamadas simultâneas à IA (2). | Produto | Nada (valores em configuração) | Especificação 5.4 e 6 | Aberta |
| QA-005 | Privacidade e LGPD antes de ampliar além do piloto: o provedor do modelo recebe as perguntas, o texto dos erros e trechos do código; por quanto tempo as conversas ficam guardadas; quem lê; avisar que o Sidinho é uma IA. Decidido em 09/12/2026 que fica fora do piloto e que o Sidinho não diz que é IA no piloto. | Produto / Jurídico | Ampliar além do piloto | Especificação 3, 5.1 e 7 | Aberta |
| QA-006 | Fase 2, atendente humano: tela do atendente no webchat (ler, responder, anexar, assumir, encerrar), fila, horário de atendimento, o que acontece fora do horário ou sem ninguém de plantão, quem atende, e a troca da bolinha do Fortics cliente a cliente. | Produto | Nada no piloto | Especificação (capítulo novo) e ADR sucessor do ADR-006 | Aberta |
| QA-007 | Pedir o telefone da pessoa uma vez e mandar a mensagem ao suporte pela API do WhatsApp (o Fortics da SIDIM), em vez de a pessoa enviar o resumo. Inclui onde guardar o telefone (a plataforma já tem `client_users.telefone`, sem validação de formato), quando pedir e o formato. Fora do piloto, decidido em 09/12/2026. | Produto / Técnica | Nada no piloto | Especificação 5.3 e ADR sucessor do ADR-011 | Aberta |
| QA-008 | Avisar a equipe quando a IA recusa a credencial do webchat (HTTP 401 ou 403)? Hoje cada pergunta falha com "Tentar de novo" para a pessoa, e a falha aparece no detalhe da conversa como "A IA recusou a credencial do webchat", sem alerta. Credencial trocada de um lado só derruba o Sidinho inteiro daquele sistema. | Produto / Técnica | Nada no piloto (dá para ver no detalhe e no log) | Especificação 7 (RN-AD) e ADR-007 (nota) | Aberta |

## Lacunas da Especificação descobertas pela arquitetura

| ID | Tema | Origem | O que foi decidido | Onde está na Especificação | Situação |
|---|---|---|---|---|---|

Nenhuma.

## QA-003 — Textos do Sidinho

- Em 09/12/2026 a Helena revisou os textos da janela, das recusas e dos encaminhamentos. Estão na Especificação 5.7 e em RN-CV-08, e todos ficam em `Chat:Textos` (configuração), inclusive as recusas que o M1 tinha deixado no código.
- Na revisão, a saudação e a mensagem grande vieram sem o nome do sistema e sem o limite; o webchat preenche os dois (`{sistema}` e `{limite}` na configuração). "Espere a resposta antes de começar uma nova conversa" virou "Aguarde a resposta anterior para começar uma nova conversa", no mesmo tom das outras.
- Falta revisar: a oferta no erro ("Apareceu um erro nesta tela. Quer que eu te explique?") e a mensagem da pessoa ao clicar em "Explicar" (M5), e os textos do resumo para o suporte (convite, botões, avisos e o modelo do resumo, em RN-CV-08), escritos na construção.

## QA-005 — Privacidade e LGPD

- Em 09/12/2026 a Helena decidiu deixar privacidade e LGPD fora do piloto e não dizer que o Sidinho é uma IA no piloto.
- Antes de ligar para mais clientes, decidir: o que pode sair para o provedor do modelo; guarda e exclusão das conversas; quem na SIDIM lê (hoje, quem tem `webchat.conversas`); aviso de que é IA. O texto das mensagens e dos erros pode ter dado de paciente ou de aluno.

## QA-006 — Atendente humano

- Em 09/12/2026 a Helena decidiu lançar o piloto sem atendente humano, com a bolinha do Sidinho convivendo com a do Fortics, e construir o atendente depois, com o que o piloto mostrar.
- O modelo de dados já reserva situações e tipos de evento da fase 2 (Especificação 3, ADR-009), e a IA já devolve a marca "precisa de pessoa" e o motivo (ADR-007): a transferência é do webchat.
- Com o atendente humano, a bolinha do Sidinho substitui a do Fortics no cliente que entrar.
- Até lá, o encaminhamento oferece o resumo da conversa para a pessoa enviar pelo WhatsApp do suporte ou colar no balão (ADR-011). Com o atendente, decidir se o resumo continua para quem estiver fora do horário.

## QA-007 — Telefone da pessoa e envio pela API do WhatsApp

- Proposta da Helena em 09/12/2026: pedir o telefone uma vez (no começo, se a pessoa abriu o chat; no encaminhamento, se foi o Sidinho), guardar por cliente e pessoa, e mandar a mensagem ao Fortics da SIDIM pela API do WhatsApp, para a equipe chamar a pessoa.
- No mesmo dia ficou fora do piloto: ler e gravar o telefone na plataforma é outro ponto de integração com o SINC, e o link com o resumo (ADR-011) resolve sem pedir o telefone.
- Para decidir depois: onde fica o telefone (`client_users.telefone` já existe e é preenchido pelo Admin, pelo formulário de ticket e por `POST /api/v1/client_users/telefones`, sem validação de formato), o formato (55, DDD e número), quando pedir, o consentimento (QA-005) e a API do WhatsApp usada pelo Fortics.

## QA-008 — Alerta de credencial recusada pela IA

- Encontrada no M2: o ADR-007 não diz o que fazer quando a IA responde 401 ou 403. O webchat grava a falha com o motivo `credencial_recusada` (evento `ia_falhou`) e a pessoa vê a falha comum, com "Tentar de novo".
- No M4 a administração mostra o motivo no detalhe da conversa, mas não alerta: ninguém percebe até abrir uma conversa ou ler o log.
- Para decidir: se vale um aviso no topo da administração quando houve credencial recusada nas últimas horas, um indicador de falhas por motivo, ou um aviso fora do webchat (e-mail, monitoramento pela `GET /api/v1/saude`).
