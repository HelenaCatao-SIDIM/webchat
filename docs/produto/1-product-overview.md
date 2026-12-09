# Webchat (Sidinho) — Documentação do Produto

09/12/2026 · Helena

Origens: [`docs/origem/regras-assistente-v1.md`](../origem/regras-assistente-v1.md) (regras de 09/12/2026, escritas para o chat dentro do SINC), a branch `claude/pensive-cray-j6o6ok` do repositório do SINC (capítulo 15, SINC ADR-040 e SINC ADR-041, não mergeada) e as decisões da conversa de 09/12/2026 com a Helena.

## Como esta documentação funciona

| # | Documento | Pergunta que responde | Muda quando | Leitor principal |
|---|---|---|---|---|
| 1 | Product Overview | O que é o produto? | Raramente: identidade, público ou visão | Todos |
| 2 | Especificação Funcional | Como o produto funciona? | Muda um comportamento, campo, status ou regra | Produto, desenvolvimento, testes |
| 3 | Arquitetura | Como é construído? | Muda a tecnologia ou a forma de construir | Desenvolvimento |
| 4 | ADRs | Por que decidimos assim? | Toda decisão técnica relevante (novo registro, nunca edição) | Desenvolvimento, gestão |
| 5 | Changelog | O que mudou em cada versão? | A cada entrega | Usuários, suporte, gestão |
| 6 | Questões em aberto | O que ainda falta decidir? | Surge uma dúvida, ou uma questão é decidida e migra | Produto, desenvolvimento, gestão |
| 7 | Escopo do MVP | O que entra no piloto, e até onde? | Uma capacidade entra, sai ou muda de limite | Produto, desenvolvimento, gestão |
| 8 | Milestones do MVP | Em que ordem construímos o piloto? | O plano de entrega muda ou um milestone avança | Produto, desenvolvimento, gestão |

### Onde registrar cada mudança

| O que aconteceu | Onde registrar |
|---|---|
| Mudou uma regra, campo, status ou fluxo | Especificação + linha no Controle de versão dela |
| Mudou uma tecnologia, padrão ou estrutura técnica | Novo ADR + atualização da Arquitetura |
| Uma decisão em aberto foi fechada | Especificação (se é comportamento) ou ADR (se é técnica); a QA passa a Decidida com o destino |
| Uma funcionalidade foi entregue ou corrigida | Changelog, em Não lançado até virar versão |
| Mudou público, objetivo ou visão | Product Overview |
| Surgiu um tema sem definição | Questões em aberto, novo QA-XXX |
| Uma decisão de arquitetura revelou requisito funcional novo | Lacunas da Especificação (SPEC-NEW / SPEC-FUT) na aba de Questões; depois incorporada na Especificação |
| Mudou o que entra no piloto ou o limite de uma capacidade | Escopo do MVP + Especificação, seção 8.0 |
| Mudou o plano de entrega ou o status de um milestone | Milestones do MVP (aba 8) |
| Mudou algo que é construído no SINC (bolinha, passe, liberação, permissões na plataforma) | Esta documentação **e** a documentação do SINC (`docs/produto/` do repositório do SINC), no mesmo dia |

### Convenções

- Regras de negócio: código RN-<MÓDULO>-<NN> permanente; removida = Revogada em vX.Y. Módulos: BO (bolinha no ERP), CV (conversa), IA (integração com as IAs), AD (administração).
- Versão da Especificação: v<maior>.<menor> (ajuste sobe o menor; escopo ou modelo sobe o maior).
- ADRs: ADR-NNN sequencial; aceito não é editado; mudança gera ADR sucessor.
- Versão do produto: MAJOR.MINOR.PATCH.
- Rastreio: o Changelog cita RNs e ADRs; cada ADR cita seções da Especificação.
- Códigos do SINC são citados com o prefixo "SINC" (ex.: SINC ADR-032, SINC RN-PQ-40), para não confundir com os códigos deste produto.
- Todo commit atualiza `docs/produto/` (Changelog em Não lançado; Especificação com linha no Controle de versão; migration ou rota exige Arquitetura no mesmo commit).

## Product Overview

O webchat é o serviço de chat da SIDIM dentro dos ERPs. Quem usa o ERP conversa com o **Sidinho**, que responde dúvidas sobre o sistema com a IA daquele ERP. A bolinha do Sidinho chega ao ERP pelo `sinc.js` que o ERP já carrega, e é ligada ou desligada no SINC Admin, sem nada novo no ERP de destino.

### Para quem

- **Quem usa o ERP** (servidor de prefeitura, escola, unidade de saúde): tira a dúvida na hora, na tela onde está, inclusive quando aparece um erro.
- **Equipe da SIDIM** (suporte, produto, desenvolvimento): acompanha as conversas e vê o caminho que a IA seguiu para responder.
- **Fase 2 — atendentes de suporte**: recebem no webchat as conversas que o Sidinho não resolveu e respondem por ali.

### Problema que resolve

O suporte da SIDIM responde, uma a uma, dúvidas que o próprio sistema poderia explicar: onde fica uma tela, por que um botão não aparece, o que significa um erro. Hoje a pessoa sai do ERP e abre o atendimento do Fortics (WhatsApp ou webchat), espera um atendente e explica de novo o que estava fazendo. Cada conversa no Fortics custa dinheiro e tempo da equipe.

### O que o produto precisa responder

- Quantas dúvidas o Sidinho resolve sem uma pessoa?
- Quais assuntos e quais erros de tela mais geram conversa?
- Quando a IA não resolve, por quê (baixa confiança, assunto fora do escopo, pessoa irritada, pedido de atendente)?
- Abrir a bolinha automaticamente quando aparece um erro faz a pessoa usar o chat?

### Princípios do produto

| Princípio | O que significa |
|---|---|
| Não atrapalhar o ERP nem o SINC | O chat carrega só quando é aberto, falha sem derrubar o painel do SINC e tem um X para sair da frente. |
| Nada novo no ERP de destino | Tudo chega pelo `sinc.js` e é ligado no SINC Admin. |
| Uma IA por ERP | Cada sistema tem a sua IA, com o conhecimento daquele sistema; o webchat escolhe pela origem da conversa. |
| Mesmas pessoas, mesmas regras | Os usuários da SIDIM e as pessoas dos ERPs são os da plataforma SIDIM, as mesmas do SINC e do ReportS. |
| Tudo fica registrado | Cada conversa guarda os eventos desde o primeiro dia, para medir o piloto e para construir o atendimento humano sem migrar dados. |
| Simples de operar | Stack que a equipe já usa (.NET, PostgreSQL, Linux), no mesmo servidor e no mesmo modelo do ReportS. |

### O que o produto não é

- Não é o canal de atendimento humano no piloto: quem o Sidinho não resolve continua indo para o atendimento do Fortics, com um resumo da conversa pronto para enviar pelo WhatsApp do suporte ou colar no balão (ADR-011).
- Não consulta dados do cliente no piloto: nem tickets do SINC, nem o banco do ERP. Responde sobre as regras do sistema.
- Não substitui o SINC: a liberação, a bolinha e o cadastro de pessoas continuam no SINC e na plataforma.
- Não é um helpdesk genérico (fila, SLA, tabulação, relatórios de atendimento): isso é fase 2, se o piloto der resultado.

### Objetivos

- **Piloto**: o Sidinho no SERP de um cliente, com a bolinha convivendo com a do Fortics, sem atendente humano (Escopo do MVP, aba 7).
- Medir no piloto: conversas, respostas avaliadas como "ajudou", conversas que precisaram de pessoa e conversas abertas por erro na tela.
- Prazo: a definir pela Helena depois dos milestones (aba 8).

### Visão futura

1. **Atendente humano no webchat**: quando o Sidinho não resolve, a conversa passa para uma pessoa da SIDIM, que lê tudo e responde (com anexos) numa tela do webchat. Com isso, a bolinha substitui a do Fortics, cliente a cliente (QA-006).
2. **Consulta ao SINC**: o Sidinho passa a ver os tickets e atendimentos do cliente.
3. **Consulta ao banco do ERP**: o Sidinho passa a olhar os dados do cliente para explicar um caso concreto.
4. **Outros ERPs**: SE, SCA e Saúde, cada um com a sua IA.

### Em aberto

Ver aba 6: QA-001 (onde roda o SERPIA), QA-002 (como o SERP mostra erro na tela), QA-003 (textos do Sidinho), QA-004 (limites do piloto), QA-005 (privacidade e aviso de IA, antes de ampliar), QA-006 (atendente humano, fase 2), QA-007 (telefone da pessoa e envio pela API do WhatsApp, depois do piloto).
