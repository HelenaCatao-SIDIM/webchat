# M1 — Base do webchat: registro da entrega

Entregue em 09/12/2026, no repositório `webchat`, branch `claude/eloquent-turing-c59y3q`.

## O que há de novo no sistema

- Existe o serviço do webchat, por enquanto só em desenvolvimento, com uma IA simulada no lugar do SERPIA.
- A janela do Sidinho:
  - abre com a saudação;
  - mostra a pergunta na hora, bloqueia a caixa e mostra "digitando…"; depois de 20 segundos, mostra "Ainda estou verificando…";
  - traz a resposta mesmo que a pessoa feche a janela ou recarregue a página no meio da espera.
- Cada resposta da IA tem "Isso ajudou?" (Sim ou Não), uma vez por resposta.
- Quando a IA diz que precisa de uma pessoa, a janela mostra a orientação e depois o texto que manda procurar o atendimento no balão do canto da tela.
- IA fora do ar, lenta demais ou com resposta estranha: a janela mostra a falha e o botão "Tentar de novo".
- Mensagem grande demais ou perguntas demais na mesma hora são recusadas, com o texto que diz o que fazer.
- "Nova conversa" encerra a conversa; conversa parada por 60 minutos é encerrada sozinha.
- Chave geral desligada, passe inválido ou sistema sem IA: a janela mostra "O Sidinho não está disponível agora…".
- Cada pessoa só vê a própria conversa.
- Uma página de teste (`/dev/host`) faz o papel do ERP com o `sinc.js`: bolinha, X, janela, escolha de pessoa, cliente, sistema, tipo de passe e tema.

## O que foi construído

Solução `Webchat.sln`, com `src/Webchat.Api` (.NET 8, um projeto só) e `tests/Webchat.Tests` (xUnit).

| Pasta | Conteúdo |
|---|---|
| `Configuracao/Opcoes.cs` | Opções `Passe`, `Chat` (com `Textos`), `Trabalho`, `Janela`; `Ias` é um dicionário por sistema (`Ia/CatalogoDeIas.cs`) |
| `Dominio/Valores.cs` | Valores gravados no banco (situações, desfechos, origens, remetentes, tipos, avaliações, eventos, autores), já com os da fase 2; `Pessoa` (sistema, cliente, pessoa) |
| `Dados/` | `WebchatDbContext` (snake_case, `CHECK` nos valores fixos, índices únicos parciais), entidades `Conversa`, `Mensagem`, `Evento`, migração `Inicial` com o gatilho `eventos_so_inclusao` |
| `Passe/PasseDoChat.cs` | JwtBearer com o segredo do passe (HS256 só, emissor `sinc`, público `webchat`, 30 s de tolerância); filtro do grupo de rotas que tira a pessoa do passe e confere a chave geral e a IA do sistema; `GeradorDePasse` para a página de teste e os testes; validação que impede subir com segredo curto ou com o de desenvolvimento fora do desenvolvimento |
| `Conversas/` | `ServicoDeConversas` (estado, perguntar, avaliar, tentar de novo, nova conversa, encerrar inativas), `RotasDaConversa`, `EstadoDaJanela` (o que a API devolve), `ErroDoChat` (recusas viram ProblemDetails com `codigo`) |
| `Ia/` | Contrato do ADR-007 (`PerguntaParaIa`, `RespostaDaIa.Ler`), `IaSimulada` (comandos na pergunta), `IFabricaDeClientesDeIa` e `CatalogoDeIas` |
| `Trabalho/` | `RespondedorDePerguntas` (fila no banco, `SKIP LOCKED`, limite de chamadas, tempo limite, recuperação ao iniciar), `EncerradorDeInativas` (a cada 5 minutos), `SinalDePerguntas` |
| `Seguranca/` | CSP da janela, `X-Frame-Options: DENY` no resto, `nosniff`, `no-referrer` |
| `Saude/` | `GET /api/v1/saude` |
| `wwwroot/janela/` | `index.html`, `janela.css`, `janela.js`, `texto.js` |
| `HostDeTeste/` | `host.html`, `host.css`, `host.js`, rotas `/dev/host` e `/dev/passe` (só em desenvolvimento; a pasta não é publicada) |

Rotas da janela, códigos de recusa, mensagens entre o `sinc.js` e a janela e chaves de configuração estão na Arquitetura ("Arquivos e API").

Testes:
- **.NET.** 52 testes de passe, conversa, IA, segurança, eventos, log e recuperação. Cada execução cria um banco PostgreSQL novo pelas migrações e o apaga no fim.
- **Node.** 7 testes de `texto.js`.
- **Navegador.** A verificação na página de teste foi feita com Playwright, item a item do "Pronto quando". Todos passaram, inclusive o excesso de perguntas e a chave geral desligada (com o servidor rodando com `Chat__PerguntasPorHora=1` e `Chat__Ativo=false`).

## Decisões tomadas que a documentação não previa

- **A conversa só é gravada na primeira pergunta.**
  - Abrir a janela sem perguntar não cria nada.
  - A saudação vem no estado (`saudacao`), e a janela a mostra.
  - Na primeira pergunta, a saudação é gravada como mensagem, junto com o evento `aberta`.
  - Registrado como esclarecimento na Especificação v1.1 (RN-CV-02).
- **Toda rota da janela devolve o estado inteiro da janela.** São poucas mensagens por conversa. Isso evita uma segunda chamada depois de cada ação. Avaliar e "Nova conversa" devolvem 200 com o estado, e não 204 como a Arquitetura planejava.
- **"Tentar de novo" é uma rota própria:** `POST /api/v1/conversa/mensagens/{id}/tentar-de-novo`.
  - A mesma pergunta volta a pendente.
  - Gera outro evento `pergunta_enviada`, com `nova_tentativa: true`.
  - Só a última pergunta da conversa que falhou pode ser reenviada.
  - Não conta no limite por hora.
- **A falha não é uma mensagem.** É a situação da pergunta (`falhou`). A janela desenha o texto de falha a partir dela, e por isso "Tentar de novo" só troca a situação.
- **O encaminhamento é uma mensagem do tipo `encaminhamento`, com remetente `sidinho`.**
  - O texto vem da configuração (`Chat:Textos:Encaminhamento`).
  - Quando a IA não deu texto, o resultado da IA fica guardado no encaminhamento, para a administração (M4) mostrar o caminho.
  - O remetente `sistema` continua reservado.
- **Resposta da IA sem texto e sem a marca também encaminha**, com o motivo `resposta_vazia`. Assim a pessoa nunca fica sem resposta. Esclarecimento na Especificação v1.1 (RN-CV-08).
- **O histórico enviado à IA tem só perguntas respondidas e respostas da IA.**
  - Papéis `user` e `assistant`, como o SERPIA já espera.
  - Saudação e encaminhamento (textos do webchat) não vão.
  - Esclarecimento em RN-IA-02.
- **O motivo de "precisa de pessoa" fica no evento `precisa_de_pessoa`** (`dados.motivo`), não numa coluna da conversa. A conversa só tem `precisou_de_pessoa`.
- **O banco garante as regras de contagem.**
  - Há um índice único parcial para "uma conversa aberta por pessoa" e outro para "uma pergunta pendente por conversa".
  - Toda alteração trava a linha da conversa.
  - Cinco envios simultâneos da mesma pessoa resultam em um 202 e quatro 409 (há teste).
- **A recusa (`ErroDoChat`) vira ProblemDetails dentro do filtro do passe, e não no tratador de exceções.** No .NET 8, o tratador de exceções registra cada exceção como erro no log, e um 409 ou 429 esperado não é erro.
- **Passe bem assinado sem sistema, cliente ou pessoa responde 401 `passe_invalido`**, e não 403.
- **Seção `Ias` sem diferença de maiúsculas, e o sistema do passe vai para minúsculas.** O código do SINC é minúsculo (`erp_systems.codigo`).
- **`appsettings.Local.json` fica antes das variáveis de ambiente**, que continuam valendo mais.
- **A fábrica de clientes de IA (`IFabricaDeClientesDeIa`) é o ponto de troca.** Os testes trocam a IA por uma controlada; o M2 acrescenta ali o cliente HTTP do SERPIA.
- **Na IA simulada, `[falha-uma-vez]`** falha na primeira vez para aquele texto e responde no "Tentar de novo". Serve para ver o botão funcionando na página de teste.
- **Mensagens da janela para o `sinc.js`:** vão com destino `*`, porque a janela não sabe a origem do ERP, e só levam pedidos (nunca o passe). As do `sinc.js` para a janela são aceitas só de `window.parent`.
- **Renovação do passe:** a janela pede outro quando faltam menos de 60 segundos para vencer, e uma vez depois de um 401. Sem resposta do pai em 15 segundos, mostra indisponível.

## O que o próximo milestone precisa saber

- **M2 (SERPIA).**
  - Implementar o cliente HTTP em `FabricaDeClientesDeIa` (hoje ela recusa IA que não seja simulada) e fazer `CatalogoDeIas.Configuracao` aceitar IA com `Endereco`. Hoje só aceita `Simulada`.
  - O corpo enviado já está no formato do ADR-007 (`PerguntaParaIa`, com teste dos nomes).
  - `RespostaDaIa.Ler` já lê o formato do SERPIA. Falta testar contra uma resposta real.
  - O tempo limite é `Ias:serp:TempoLimiteSegundos` (padrão 200). A credencial vai em `Ias__serp__Credencial`.
  - O log não pode levar a mensagem de exceção do cliente HTTP, só o tipo.
- **M3 (bolinha no SINC).**
  - O `sinc.js` deve seguir as mensagens da Arquitetura e o comportamento de `HostDeTeste/host.js`:
    - cria o quadro no primeiro clique;
    - responde `webchat:pedir-passe` com `sinc:passe` ou `sinc:sem-passe`;
    - avisa `sinc:visivel`;
    - fecha em `webchat:minimizar`.
  - O passe deve ter `iss` `sinc`, `aud` `webchat`, `exp` de 10 minutos e as claims `sistema`, `tenant_id` e `external_user_id`, assinado em HS256 com o segredo do passe.
  - Em produção, `Janela:QuadroPermitidoEm` é `https:`.
- **M4 (administração).**
  - Usar `mensagens.resultado_ia` (jsonb) e os eventos.
  - A avaliação está em `mensagens.avaliacao`, e o motivo do encaminhamento em `eventos.dados->>'motivo'`.
  - Respostas e encaminhamentos têm `pergunta_id`, que liga cada um à pergunta.
  - A administração não pode ser aberta em quadro: o middleware de segurança já faz isso para tudo fora de `/janela` e `/dev`.
  - Persistir as chaves do Data Protection, que o cookie de login vai precisar (hoje há só o aviso de chave em memória ao subir).
- **M6 (implantação).** `Banco:MigrarAoIniciar` fica `false` em produção. Decidir no M6 se as migrações rodam pelo `bin/deploy` (pacote de migração do EF) ou ao subir.

## Diferenças em relação à documentação e por quê

- **Avaliação e "Nova conversa" devolvem 200 com o estado** (planejado: 204). O motivo está nas decisões acima. A Arquitetura foi atualizada.
- **Rota nova `tentar-de-novo`**, que a Arquitetura não listava. A Arquitetura foi atualizada.
- **A Arquitetura citava `plataforma_development` no desenvolvimento.** Ela só é usada a partir do M4. Texto ajustado.

## Para a documentação

- **ADR (sugestão), recusas da API.** ProblemDetails com o campo `codigo` e o texto que a janela mostra em `detail`. Tratadas no filtro do passe, sem passar pelo tratador de exceções, para não registrar erro no log.
- **ADR (sugestão), estado inteiro.** Toda rota da janela devolve o estado inteiro (`EstadoDaJanela`), em vez de respostas parciais.
- **ADR (sugestão), regras no banco.** Regras de contagem garantidas no banco: índices únicos parciais, trava da linha da conversa e gatilho dos eventos.
- **Lacuna (resolvida na Especificação v1.1).** Saudação, falha e encaminhamento: o que é mensagem gravada e o que é desenho da janela.
- **QA-003.** Os textos novos de recusa estão listados na seção QA-003 das Questões em aberto, para a revisão dos textos.
- **QA-004.** Sem mudança. Os valores estão em configuração e são os propostos.
