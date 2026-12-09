# Escopo do MVP

Fonte de verdade do que entra no piloto do Sidinho. Prevalece sobre a Especificação no que é MVP; a Especificação (seção 8.0) lista as regras limitadas.

Classificação: MVP · MVP básico · MVP somente integral · PÓS.

Ajustes de 09/12/2026: matriz criada. Piloto sem atendente humano, só no SERP, convivendo com a bolinha do Fortics, liberado para um cliente.

## 1. Bolinha no ERP (construída no SINC)

| Capacidade | Classificação | Escopo no MVP | Fora do MVP / Limite | Observação / Regra |
|---|---|---|---|---|
| Liberar por sistema e cliente | MVP | Liga e desliga no SINC Admin, nasce desligado, com log | — | RN-BO-01 |
| Chave geral | MVP | Desliga o Sidinho para todos, no webchat | — | RN-BO-02 |
| Bolinha com X | MVP | Canto de baixo à direita, acima da do Fortics, altura por sistema; X esconde até recarregar | Contador de mensagens na bolinha | RN-BO-03 a RN-BO-08 |
| Abertura no erro | MVP básico | Oferta "Quer que eu te explique?" em qualquer erro do SERP, inclusive com a bolinha escondida | Outros ERPs | RN-BO-09 a RN-BO-11; QA-002 |

## 2. Conversa

| Capacidade | Classificação | Escopo no MVP | Fora do MVP / Limite | Observação / Regra |
|---|---|---|---|---|
| Conversar com o Sidinho | MVP | Perguntar, "digitando…", resposta em texto simples, uma pergunta por vez, retomar ao reabrir, "Nova conversa" | Anexos da pessoa; área da tela em toda pergunta | RN-CV-01 a RN-CV-06, RN-CV-11, RN-CV-13 |
| Avaliar a resposta | MVP | "Isso ajudou? Sim / Não" em cada resposta com texto da IA | Comentário livre na avaliação | RN-CV-07 |
| Quando não resolve | MVP básico | Mostra a orientação da IA e o encaminhamento para o atendimento do Fortics, com texto por motivo e o resumo para enviar pelo WhatsApp do suporte ou copiar; marca "precisou de pessoa" com o motivo | Transferir para atendente no webchat; pedir o telefone e mandar pela API do WhatsApp | RN-CV-08; ADR-011; QA-006; QA-007 |
| Falha e limites | MVP | Mensagem de falha com "Tentar de novo"; limites contados no servidor | — | RN-CV-09, RN-CV-10; QA-004 |
| Conversa aberta pelo erro | MVP básico | Começa com o texto do erro e a área da tela | Outros ERPs | RN-CV-12 |

## 3. IA

| Capacidade | Classificação | Escopo no MVP | Fora do MVP / Limite | Observação / Regra |
|---|---|---|---|---|
| IA por sistema | MVP básico | Só o SERP, com o SERPIA | SE, SCA, Saúde | RN-IA-01; ADR-007 |
| Contrato e caminho da IA | MVP | Pergunta, histórico e contexto; resposta com diagnóstico guardado | — | RN-IA-02 a RN-IA-05 |
| Consultar o SINC (tickets, atendimentos) | PÓS | — | Fase seguinte | Product Overview, visão futura |
| Consultar o banco do ERP | PÓS | — | Depois da consulta ao SINC | Product Overview, visão futura |

## 4. Administração

| Capacidade | Classificação | Escopo no MVP | Fora do MVP / Limite | Observação / Regra |
|---|---|---|---|---|
| Login e permissões da plataforma | MVP | E-mail e senha da plataforma; permissão `webchat.conversas` | Login único entre serviços | RN-AD-01, RN-AD-02; ADR-003 |
| Lista de conversas com indicadores | MVP | Filtros e indicadores do piloto | Exportar, relatórios | RN-AD-03, RN-AD-04, RN-AD-06 |
| Detalhe com o caminho da IA | MVP | Conversa em balões e diagnóstico de cada resposta | Editar ou apagar | RN-AD-05, RN-AD-07 |

## 5. Atendimento humano (fase 2)

| Capacidade | Classificação | Escopo no MVP | Fora do MVP / Limite | Observação / Regra |
|---|---|---|---|---|
| Tela do atendente (ler, responder, anexar, assumir, encerrar) | PÓS | — | Fase 2 | QA-006 |
| Fila, horário, fora do horário, SLA, tabulação | PÓS | — | Fase 2 | QA-006 |
| Substituir a bolinha do Fortics | PÓS | — | Cliente a cliente, depois do atendente | QA-006 |

## 6. Operação

| Capacidade | Classificação | Escopo no MVP | Fora do MVP / Limite | Observação / Regra |
|---|---|---|---|---|
| Implantação no servidor | MVP | Usuário, serviço, nginx, domínio, banco, backup, SERPIA ligado | Homologação | ADR-010; QA-001 |
| Privacidade, LGPD e aviso de IA | PÓS | — | Antes de ampliar além do piloto | QA-005 |

## Divergências a decidir

| # | Tema | O que a matriz diz | O que está registrado | Pergunta |
|---|---|---|---|---|

Nenhuma.
