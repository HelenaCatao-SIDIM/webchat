# Questões em aberto

O que ainda falta decidir. Quando uma questão é decidida, a decisão vai para a Especificação (comportamento) ou para um ADR (técnica), e o status vira Decidida com o destino.

## Registro

| ID | Questão | Tipo | Bloqueia | Vai morar em | Status |
|---|---|---|---|---|---|
| QA-001 | Onde roda o SERPIA em produção: no servidor do SINC (só em `127.0.0.1`) ou em outro servidor (atrás de HTTPS)? Inclui a memória que ele usa com o código do SERP carregado e o acesso do servidor ao Azure DevOps para atualizar o código do SERP. | Técnica | M6 | ADR-010 (nota ou sucessor) | Aberta |
| QA-002 | Como o SERP mostra os erros na tela (onde aparecem, que elemento, exemplos de texto), para o `sinc.js` reconhecer. | Produto / Técnica | M5 | Especificação 4.3 e ADR-008 (nota) | Aberta |
| QA-003 | Textos do Sidinho: saudação, oferta no erro, mensagem da pessoa ao explicar, encaminhamento, falha, indisponível, demora e limites. Há proposta na Especificação. | Produto | Nada (ajustável na construção) | Especificação 4 e 5 | Aberta |
| QA-004 | Limites do piloto: tamanho da mensagem (proposta 1.000 caracteres), perguntas por hora (20), inatividade até encerrar (60 minutos), mensagens de histórico enviadas à IA (10), chamadas simultâneas à IA (2). | Produto | Nada (valores em configuração) | Especificação 5.4 e 6 | Aberta |
| QA-005 | Privacidade e LGPD antes de ampliar além do piloto: o provedor do modelo recebe as perguntas, o texto dos erros e trechos do código; por quanto tempo as conversas ficam guardadas; quem lê; avisar que o Sidinho é uma IA. Decidido em 09/12/2026 que fica fora do piloto e que o Sidinho não diz que é IA no piloto. | Produto / Jurídico | Ampliar além do piloto | Especificação 3, 5.1 e 7 | Aberta |
| QA-006 | Fase 2, atendente humano: tela do atendente no webchat (ler, responder, anexar, assumir, encerrar), fila, horário de atendimento, o que acontece fora do horário ou sem ninguém de plantão, quem atende, e a troca da bolinha do Fortics cliente a cliente. | Produto | Nada no piloto | Especificação (capítulo novo) e ADR sucessor do ADR-006 | Aberta |

## Lacunas da Especificação descobertas pela arquitetura

| ID | Tema | Origem | O que foi decidido | Onde está na Especificação | Situação |
|---|---|---|---|---|---|

Nenhuma.

## QA-005 — Privacidade e LGPD

- Em 09/12/2026 a Helena decidiu deixar privacidade e LGPD fora do piloto e não dizer que o Sidinho é uma IA no piloto.
- Antes de ligar para mais clientes, decidir: o que pode sair para o provedor do modelo; guarda e exclusão das conversas; quem na SIDIM lê (hoje, quem tem `webchat.conversas`); aviso de que é IA. O texto das mensagens e dos erros pode ter dado de paciente ou de aluno.

## QA-006 — Atendente humano

- Em 09/12/2026 a Helena decidiu lançar o piloto sem atendente humano, com a bolinha do Sidinho convivendo com a do Fortics, e construir o atendente depois, com o que o piloto mostrar.
- O modelo de dados já reserva situações e tipos de evento da fase 2 (Especificação 3, ADR-009), e a IA já devolve a marca "precisa de pessoa" e o motivo (ADR-007): a transferência é do webchat.
- Com o atendente humano, a bolinha do Sidinho substitui a do Fortics no cliente que entrar.
