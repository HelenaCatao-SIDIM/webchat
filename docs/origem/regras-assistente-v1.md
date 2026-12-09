> **Versão 1, de 09/12/2026.** Escrita antes da decisão de o chat ser um microserviço separado do SINC. As seções 2 (servidor, fila e tráfego) e 4 (dados e privacidade) valem para o serviço do chat, e não mais para o Rails do SINC; a seção 5 muda onde a escalada acontece. Uma versão 2 sai quando o desenho do microserviço for confirmado. Este arquivo não está no repositório.

# Regras para construir o Assistente sem atrapalhar o SINC

Base: código e documentação do SINC em 09/12/2026. Vale para o piloto.

## As 8 que mais protegem o SINC

1. Nada do chat carrega nem consulta o servidor até a aba Assistente ser aberta.
2. A IA nunca roda dentro de uma requisição web. Ela roda num job, em fila própria.
3. Nenhuma consulta de fundo nova. Só consulta com o chat aberto e uma resposta pendente.
4. A identidade vem só do token, nunca do pedido.
5. O que a IA devolve é tratado como texto, nunca como HTML.
6. Falha do chat não derruba o painel.
7. O conteúdo das conversas não aparece no log.
8. O chat nasce desligado, por cliente ou sistema, com chave para desligar.

## 1. Painel e páginas dos ERPs

- **Carregar só ao abrir a aba.** O painel monta em toda página de todos os ERPs. Hoje Tickets e Calendário só consultam na primeira abertura da aba (RN-PN-04).
- **Medir o tamanho do `sinc.js`.** Rode `npm run build:panel` antes e depois, fixe um teto e evite dependências pesadas (markdown, SSE, SDK). É um arquivo só (IIFE, sem divisão em partes), que todo ERP baixa, com cache de 5 minutos (ADR-014).
- **Não usar recursos que o Safari anterior à 16.4 não tem.** A Arquitetura já registra esse requisito. É um dos motivos de ser consulta curta e não stream (ADR-041).
- **Falha isolada.** Coloque um error boundary na aba. Erro do chat não pode mudar o estado de conexão, trocar o contador por "!" nem mostrar a tela de sessão expirada (RN-CH-07, RN-PN-08).
- **Mesma sessão do painel.** Reaproveite a renovação de token (RN-PN-07, RN-PN-08) e não crie outro token nem outra autenticação.
- **Nada global na página do ERP.**
  - Sem listeners em `document` ou `window` fora do Shadow DOM, e sem CSS fora dele.
  - Diálogos no container do painel, com z-index acima da janela, como em `AtendimentosModule`.
  - Hoje só tutoriais (ADR-021) e o cartão de pesquisa (ADR-030) tocam a página do ERP, por decisão registrada.
- **Texto simples** (RN-CH-09).
  - Sem `dangerouslySetInnerHTML`.
  - Links só `https`, com `rel="noopener noreferrer"`.
  - Nenhuma imagem carregada sozinha.
  - O painel roda dentro da página do ERP, então HTML vindo da IA (ou de prompt injection) executaria lá.
- **"Mostrar na tela" só inicia um tutorial que o servidor validou** (RN-CH-10).

## 2. Servidor, fila e tráfego

- **IA só em job.** O envio da mensagem grava e responde na hora (202). Com um servidor só, uma thread web presa deixa o painel de todos os ERPs mais lento.
- **Fila `chat` com worker e threads próprios.** O `config/queue.yml` tem um worker `*` com 3 threads, que também roda notificações, lembretes (todo minuto) e sincronizações. Três respostas lentas da IA parariam tudo isso. O worker padrão deixa de ser `*`.
- **Tempo limite, tentativas finitas e idempotência por mensagem, com uma resposta por vez por conversa.** O QA-048 já mostrou o que acontece com reenvio sem fim.
- **Consulta curta com condições.** Só com a aba aberta, a janela visível e uma resposta pendente, a cada 2 a 3 segundos. Ela para ao fechar ou ocultar. O aviso fora do chat segue pelo sino (45 s), então não crie uma terceira consulta. A consulta de rotina já chegou a mais de 90% do tráfego (ADR-011, ADR-020).
- **Silenciar o GET dessa consulta no `SilenceRoutinePolling`**, só GET, e atualizar o teste `silence_routine_polling_test.rb`. Sem isso o log volta a encher (ADR-020 fala de cerca de 1 GB por dia).
- **Limites contados no servidor.** Tamanho da mensagem, mensagens por minuto e uma conversa aberta. Cada mensagem custa IA, e não há limite de requisições no SINC (QA-007) nem `rack-attack` no projeto.
- **Chave de desligar.** Liberação por cliente ou sistema, desligada por padrão, mais um desligar geral, conferida na API e não só escondida na tela. Não há homologação (QA-004), então o piloto roda em produção.

## 3. Segurança, identidade e IA

- **Sistema, cliente e usuário vêm só do token** (`Api::V1::PanelAuthenticated`, RN-ID-04). Toda consulta é filtrada pelo participante. Conversa de outra pessoa responde 404, como na RN-AT-06.
- **O navegador nunca fala com a IA.** Endereço e chave da IA ficam em credentials ou variável de ambiente, nunca em banco, log ou resposta da API. O token do painel nunca vai para a IA.
- **Só o contexto da RN-CH-04.** Use a área de tela do `contextoDaTela.ts`, que mascara números e nunca manda o texto da página. Um título de tela pode conter nome de paciente.
- **Ações da IA são uma lista fechada, validada pelo servidor** (RN-CH-10).
- **Testes com IA simulada.** Nenhum teste chama a IA de verdade, para o `bin/ci` não depender de rede nem custar dinheiro.

## 4. Dados e privacidade

- **Tabelas no banco primário, não no `plataforma`, e sem chave estrangeira para ele.** O `plataforma` é compartilhado com o ReportS (permissões por tabela, mudanças só aditivas, ADR-032 e ADR-033).
- **Migrations só aditivas.** O `bin/deploy` roda `db:migrate` em todos os bancos. Faça o pacote manual de backup antes (ADR-036).
- **Eventos só de inclusão.** Nada de UPDATE nem DELETE. Banco em UTC, tela em Brasília (QA-032), protocolo com prefixo `CH-`.
- **Conteúdo fora do log.** O `filter_parameters` hoje filtra senha, e-mail, token e afins, mas não o texto das mensagens. Acrescente o parâmetro da mensagem. Não registre o prompt nem a resposta da IA, só duração, status e tamanho.
- **Dado pessoal.** A pessoa pode digitar nome de paciente ou aluno. Só ligue para cliente real depois da QA-053: provedor, guarda, quem lê e aviso de que é uma IA. A permissão de leitura no Admin deve ser própria, porque a `sinc.admin` hoje abre tudo (`CatalogoDePermissoes`).

## 5. Convivência com o que já existe

- **Escalar usa o fluxo de ticket existente** (RN-CK-01). Ele cria a tarefa no ClickUp e depois o ticket. Se falhar, nada é criado, a conversa continua e a pessoa tenta de novo. Não grave direto em `tickets` nem no ClickUp.
- **A resposta ao cliente é a notificação de ticket que já existe** (RN-NT-23, RN-NT-24). Sem um segundo caminho e sem notificação a cada mensagem.
- **Não emita eventos do chat** nas integrações de saída (`EventCatalog.emit!`) nem nos gatilhos automáticos (`GatilhoEvento`) sem decisão. Cada evento novo vira entrega em fila e pode disparar notificações e pesquisas. A pesquisa de satisfação do chat é fase 2.
- **Não mexa em `fortics_mensagens`, `fortics_atendimentos` nem na aba Atendimentos.** Eles são o espelho do Fortics (ADR-037 e ADR-039). O chat tem a lista própria dentro da aba Assistente.
- **O lado humano fica atrás de uma interface estreita:** assumir, responder, encerrar e tabular (ADR-040).

## 6. Interface

- **Siga o AGENTS.md.** Consulte `/admin/design-system`, use `Button`, `Input`, `Badge` e `Dialog`, e os tokens. Use HTML semântico, sem utilitários de texto em `h`, `p` ou `label`.
- **Balão de mensagem não é primitivo.** Não existe em `components/ui/`. O Admin tem um `Balao` local na tela de Atendimentos. Proponha o primitivo (arquivo em `components/ui/` mais uma seção em `/admin/design-system`) antes de criar outro balão avulso.
- **Tema claro e escuro** do painel (RN-PN-03), em português do Brasil.

## 7. Processo

- **O que já está decidido** (QA-052): aba Assistente, escalada em ticket, sem CPF, sem fila nem SLA. Para mudar qualquer ponto, pare e registre QA ou ADR antes. Isso vale também para balão flutuante, mais contexto para a IA e caixa humana ao vivo.
- **Todo commit atualiza `docs/produto/`.**
  - Item no Changelog, em "Não lançado".
  - Linha no Controle de versão se mexer na Especificação.
  - Migration ou rota exige Especificação ou Arquitetura no mesmo commit.
  - Nunca use `--no-verify`.
- **Ao terminar:** o capítulo 15 passa de "planejado" para "construído", e atualize 5.1, a tabela de API da Arquitetura e o catálogo de permissões.
- **Deploy:** com a chave desligada, backup antes da migration e `bin/ci` verde.

## Ordem sugerida de construção

1. Primitivo de balão no design system.
2. Tabelas, eventos e modelos, com testes.
3. API do painel, job e IA simulada.
4. Aba Assistente, com consulta curta e estados de falha.
5. Escalada em ticket.
6. Tela de leitura no Admin, com a permissão própria.
7. Liberação por cliente e chave de desligar.
8. Resolver QA-053 a QA-055 e só então ligar para um cliente.
