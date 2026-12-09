# M2 — SERPIA ligado: registro da entrega

Entregue em 09/12/2026, nos dois repositórios, branch `claude/eloquent-turing-c59y3q`:
- `webchat`: cliente HTTP da IA, barreira contra WhatsApp e telefone, SERPIA simulado;
- `serpia`: pasta `Projeto/` versionada, credencial no `/api/chat`, motivo em todo encaminhamento, textos sem contato para o webchat, `contexto`.

Verificado no navegador com o SERPIA de verdade e o modelo de verdade. Faltou o código do SERP: o SERPIA analisou um projeto de exemplo, feito para o teste. Veja "O que não foi verificado".

## O que há de novo no sistema

- As perguntas sobre o SERP são respondidas pelo SERPIA, chamado pelo servidor do webchat com a credencial do webchat.
- Tudo o que o SERPIA devolve fica guardado com a resposta: classificação, confiança, passos, evidências e métricas. A administração (M4) vai mostrar isso.
- O SERPIA recusa quem chama o `/api/chat` sem a credencial do webchat.
- Quando o SERPIA não resolve, ele marca "precisa de pessoa" e diz o motivo. A janela mostra o texto do webchat: "Não consegui resolver isso por aqui. Fale com o nosso suporte pelo atendimento, no balão do canto da tela." Os motivos são estes:
  - xingamento, irritação ou a mesma dúvida pela terceira vez;
  - pedido de atendente;
  - andamento de demanda;
  - assunto jurídico ou comercial;
  - certificado digital, extrato bancário, medida de referência ou nota que continua aguardando;
  - filtro que não existe na tela;
  - resposta sem confirmação.
- Quando há uma orientação, ela aparece antes do encaminhamento, sem contato. Exemplo do certificado digital: "...Depois de anexar, a liberação do certificado para a emissão de notas é feita pela nossa equipe de suporte."
- Nenhum texto do SERPIA para o webchat cita WhatsApp ou telefone. O painel da equipe no SERPIA continua com o WhatsApp.
- Se algum texto ainda citar WhatsApp ou telefone, nem o SERPIA nem a janela mostram esse texto. Aparece só o encaminhamento.
- Se o SERPIA estiver desligado, a janela mostra "Não consegui responder agora. Tente de novo em alguns minutos." e o botão "Tentar de novo". Quando o SERPIA volta, o botão traz a resposta.
- A falha fica registrada com o motivo: fora do ar, credencial recusada, erro, tempo limite ou resposta fora do contrato.

## O que foi construído (webchat)

| Arquivo | Conteúdo |
|---|---|
| `src/Webchat.Api/Ia/ClienteHttpDeIa.cs` | Cliente HTTP do contrato do ADR-007. Faz `POST` no `Endereco`, com `Authorization: Bearer <Credencial>` e o corpo `{ pergunta, historico, contexto }`. Erros: conexão recusada, ou que não abre em 10 s, vira `FalhaDaIa` `fora_do_ar`; 401 e 403 viram `credencial_recusada`; outro erro HTTP vira `erro`, com o status. `MotivosDeFalha` reúne os motivos do evento `ia_falhou` |
| `src/Webchat.Api/Ia/CatalogoDeIas.cs` | `FabricaDeClientesDeIa` cria a IA simulada ou o cliente HTTP. O catálogo aceita IA de verdade com endereço e credencial (`IaOptions.Completa`). `ValidacaoDasIas` confere a seção `Ias` ao subir |
| `src/Webchat.Api/Ia/ContratoDaIa.cs` | `RespostaDaIa.Ler` descarta texto que cita WhatsApp ou telefone (`CitaContatoExterno`) e marca `TextoDescartado` |
| `src/Webchat.Api/Configuracao/Opcoes.cs` | `IaOptions.TemEndereco` e `Completa` |
| `src/Webchat.Api/Trabalho/RespondedorDePerguntas.cs` | Grava no evento `ia_falhou` o motivo da `FalhaDaIa` e o `status_http`. Grava `texto_descartado` no evento `ia_respondeu`. Avisa no log, sem o texto, quando um texto é descartado |
| `src/Webchat.Api/Program.cs` | `HttpClient` nomeado `ia`: sem tempo limite próprio (vale o do trabalhador), sem redirecionamento, 10 s para conectar e resposta de até 4 MB. A seção `Ias` é validada ao subir |
| `src/Webchat.Api/appsettings.json` | `System.Net.Http.HttpClient` em Warning |
| `tools/SerpiaSimulada/` | SERPIA simulado (porta 5080), que não é publicado. O `POST /api/chat` exige a credencial do webchat (401 sem ela) e responde com a `IaSimulada` do webchat, com os mesmos comandos na pergunta. Imita dois desvios fixos do SERPIA, com texto vazio: pedido de atendente (`pedido_de_suporte`) e xingamento (`xingamento`). Tem também `GET /api/saude` |
| `tests/Webchat.Tests/Infra/SerpiaFalsa.cs` | SERPIA falso num servidor HTTP da própria máquina (porta livre), que registra o que o webchat mandou |
| `tests/Webchat.Tests/SerpiaTests.cs` | 29 testes (lista abaixo) |

Os 29 testes de `SerpiaTests.cs` cobrem:
- o pedido HTTP: caminho, credencial, tipo e corpo só com pergunta, histórico e contexto, sem nada da pessoa nem do passe;
- o resultado inteiro guardado e o histórico no contrato;
- o encaminhamento com o motivo e o texto com WhatsApp ou telefone descartado;
- as respostas 401, 403, 500 e 502, o SERPIA desligado e religado com "Tentar de novo", e a resposta fora do contrato;
- o log sem texto nem credencial;
- a validação da configuração e o reconhecimento de contato externo.

Nenhuma rota nova e nenhuma migração.

## O que foi construído (SERPIA)

Commit `e7040f2` no repositório `serpia`, branch `claude/eloquent-turing-c59y3q`.

| Arquivo | Conteúdo |
|---|---|
| `.gitignore` | `projeto/` virou `/projeto/`: só a pasta da raiz (o código analisado) fica fora do Git (ADR-007, item 1) |
| `src/AgenteSuporte.Api/Projeto/` | `ProjetoService`, `BuscaTextoService` e `GitService`, agora versionados. Com eles, o clone compila |
| `Endpoints/CredencialDoWebchat.cs` | Confere `Authorization: Bearer` contra `Webchat:Credencial` (SHA-256 e `FixedTimeEquals`). Credencial vazia em qualquer lado recusa (item 2) |
| `Endpoints/ChatEndpoints.cs` | `/api/chat` confere a credencial antes de ler o corpo e responde: 401 com `WWW-Authenticate: Bearer` e aviso no log sem a credencial; 400 para corpo inválido ou pergunta vazia; 502 para falha do agente. Marca o pedido com o canal Webchat. Devolve o `ResultadoInvestigacao` inteiro, mesmo com `ExporDiagnosticoTecnico` falso |
| `Contratos/RespostaAgente.cs` | Na resposta: `motivoEncaminhamento` e `TextoSemContato` (não serializado). Os 17 motivos ficam em `MotivosEncaminhamento`. `CanaisResposta` (Painel, Webchat). Na pergunta: `contexto` (`sistema`, `tela`, `erro`) |
| `Chat/RespostaSemConfirmacaoService.cs` | Cada desvio que encaminha grava o seu motivo e o texto sem contato (item 3). `Finalizar` (rotina final) roda nos dois canais, ao fim da investigação. No webchat, usa o texto sem contato; se ainda sobrar contato, apaga o texto e marca `contato_externo` (item 4). Resposta encaminhada sem motivo recebe `indicado_na_analise` |
| `Chat/OrientadorFiltros.cs` | Filtro não encontrado: a lista de filtros da tela vai sem a frase do WhatsApp, com o motivo `filtro_nao_encontrado` |
| `Chat/AgenteInvestigador.cs` | Motivos nos textos de reserva: `linguagem_interna`, `resposta_fora_do_escopo`, `sem_sintese`. `MontarContexto` passa tela e erro ao modelo como dado da tela, nunca como instrução: entre aspas triplas e com até 500 caracteres (item 5) |
| `Configuracao/Opcoes.cs`, `appsettings.json` | `Suporte:Webchat` guarda as orientações sem contato: medida de referência, certificado, extrato bancário e nota aguardando. `Webchat:Credencial` fica vazia no arquivo |
| `Program.cs` | Registra `WebchatOptions`. Ao subir, diz no log se a credencial do webchat está configurada e avisa quando não está. `public partial class Program` serve aos testes |
| `tests/.../WebchatTests.cs` | 35 testes novos (lista abaixo) |
| `AGENTS.md`, `README.md` | Canal do webchat, motivos, credencial e configuração |

Os 35 testes novos usam o `WebApplicationFactory`, com o modelo roteirizado e sem rede. Cobrem:
- cada desvio fixo, que no painel mantém o WhatsApp e no webchat sai sem contato e com o motivo;
- repetição, fora do escopo e baixa confiança;
- o contexto na mensagem ao modelo e a remoção de contato que sobrou;
- a API: 401 sem credencial, com credencial errada e sem credencial configurada; o resultado completo sem WhatsApp; o 400.

O item 6 (acessível só ao webchat) fica, na máquina, por conta da credencial. A rede (firewall e endereço) é da implantação (M6).

## Testes e verificação

- **Webchat, .NET.** 81 testes (52 do M1 e 29 novos).
- **Webchat, Node.** 7 testes de `texto.js`.
- **SERPIA.** 253 testes (218 que já existiam e 35 novos). Passam a partir de um clone limpo da branch, que também compila.
- **Navegador, SERPIA simulado.** Verificação com Playwright, com o SERPIA simulado na porta 5080. Todos os itens passaram.
- **Navegador, SERPIA de verdade.** O SERPIA real rodou na porta 5080, com o modelo de verdade (`gpt-5.4-mini`) e o classificador de escopo desligado. O código analisado foi um projeto de exemplo, com Cadastros > Fornecedores, a tela, o formulário e o controller. Todos os itens passaram:
  - "Como cadastro um fornecedor?" foi respondida em 15 s: "O cadastro de fornecedor fica em Cadastros > Fornecedores…". O resultado guardado traz `RegraConfirmada`, confiança alta, 4 passos, 3 evidências e 23.106 tokens;
  - "Quero falar com um atendente" e "Esse sistema é uma merda" mostram o encaminhamento do webchat, com os motivos `pedido_de_suporte` e `xingamento`;
  - "Como anexo o certificado digital para emitir nota?" mostra a orientação sem contato e o encaminhamento, com o motivo `certificado_digital`;
  - nenhum texto da janela, nem mensagem guardada, cita WhatsApp ou telefone;
  - sem credencial, ou com credencial errada, o SERPIA responde 401;
  - SERPIA desligado: a janela mostra a falha e "Tentar de novo", e o motivo gravado é `fora_do_ar`. Religado, "Tentar de novo" traz a resposta (o extrato bancário);
  - os logs dos dois serviços não têm texto de conversa nem a credencial.

## O que não foi verificado

- **O SERPIA com o código do SERP.** A cópia do `GestorComercial` não está disponível neste ambiente. A qualidade das respostas sobre o SERP de verdade (telas, filtros, permissões) foi conferida só com o projeto de exemplo. Antes do piloto, vale repetir as perguntas da verificação com o código real (M6 ou antes).
- **O classificador de escopo e o de humor pelo modelo.** Ficaram desligados para a verificação. Os desvios por regras foram verificados, e os testes do SERPIA cobrem os do classificador.

## Decisões tomadas que a documentação não previa

- **Motivos novos no evento `ia_falhou`:** `fora_do_ar` (não conectou), `credencial_recusada` (HTTP 401 ou 403) e `status_http` nos dados. Com eles, a administração e o log mostram se o problema é o SERPIA parado ou a credencial errada. `erro` continua para as outras respostas de erro.
- **Barreira contra WhatsApp e telefone nos dois lados.** A Especificação põe a regra na IA (RN-IA-05), e o SERPIA agora a cumpre. Mesmo assim, os dois conferem o texto final:
  - o SERPIA, em `Finalizar`;
  - o webchat, em `RespostaDaIa.Ler`.

  O que eles procuram: o nome WhatsApp, o link `wa.me` e números com DDD entre parênteses ou com o 55. A palavra "telefone" sozinha não conta, porque o SERP tem campos com esse nome. Texto que cita contato externo não aparece: vale o encaminhamento, com o motivo `contato_externo`. Registrado na Especificação v1.2.
- **Um canal por chamada no SERPIA.** Painel e webchat têm textos diferentes para o mesmo desvio. Os textos do painel não mudaram; os do webchat ficam em `Suporte:Webchat`. O canal é decidido pela rota (`/api/chat` = webchat), nunca pelo JSON.
- **Lista de motivos do SERPIA.** O ADR-007 citava oito tipos de encaminhamento. O SERPIA devolve 17 motivos, em minúsculas com sublinhado:
  - `xingamento`, `exaltacao`, `repeticao`, `pedido_de_suporte`, `andamento_de_demanda` e `juridico_comercial`;
  - os desvios fixos: `medida_de_referencia`, `certificado_digital`, `extrato_bancario`, `nota_aguardando` e `filtro_nao_encontrado`;
  - `baixa_confianca`;
  - os textos de reserva: `linguagem_interna`, `resposta_fora_do_escopo` e `sem_sintese`;
  - `indicado_na_analise`: o modelo marcou que precisa de pessoa;
  - `contato_externo`.
- **Assunto alheio, ilegal ou tentativa de mudar as regras não encaminha.** O SERPIA já respondia esses casos sem WhatsApp. O texto é o mesmo nos dois canais, sem "precisa de pessoa".
- **`/api/chat` sempre devolve o resultado inteiro.** O webchat guarda tudo e mostra só a `respostaFuncional`. `ExporDiagnosticoTecnico` vale só para o painel.
- **Credencial obrigatória também em desenvolvimento.** O SERPIA sem `Webchat:Credencial` recusa todo `/api/chat`, em vez de ficar aberto.
- **Configuração do webchat conferida ao subir.** O webchat não sobe nestes casos:
  - IA de verdade sem endereço ou sem credencial;
  - fora do desenvolvimento, endereço `http` que não seja da própria máquina, ou credencial com menos de 32 caracteres;
  - IA simulada em produção.

  Antes, uma IA configurada pela metade só deixava o sistema "sem IA" (janela indisponível), sem aviso.
- **Sem redirecionamento na chamada à IA**, para a credencial não seguir para outro endereço.
- **Conexão em até 10 segundos.** Um SERPIA parado não segura a pessoa até o tempo limite de 200 segundos.
- **SERPIA simulado como projeto à parte** (`tools/SerpiaSimulada`), e não como rota da página de teste. Assim ele pode ser desligado sozinho, como o SERPIA de verdade, e usa a mesma porta (5080).

## O que o próximo milestone precisa saber

- Em desenvolvimento, o SERPIA (simulado ou de verdade) entra no `appsettings.Local.json` do webchat:
  `{ "Ias": { "serp": { "Simulada": false, "Endereco": "http://localhost:5080/api/chat", "Credencial": "<a mesma do SERPIA>" } } }`.
  Sem isso, o webchat continua com a IA simulada dentro dele.
- Para rodar o SERPIA de verdade localmente, ele precisa destas variáveis:
  - `OPENAI_API_KEY`;
  - `Projeto__Raiz`, apontando para uma cópia do SERP;
  - `Webchat__Credencial`, com o mesmo valor do webchat.

  Depois, rode `dotnet run --project src/AgenteSuporte.Api` (porta 5080).
- Em produção, a credencial vai em `Ias__serp__Credencial` no webchat e em `Webchat__Credencial` no SERPIA, com 32 caracteres ou mais. O endereço precisa ser `https`, ou `http://127.0.0.1` se o SERPIA rodar no mesmo servidor (QA-001).
- M4 (administração):
  - o caminho da IA está em `mensagens.resultado_ia`: na resposta, quando há texto da IA; no encaminhamento, quando não há texto;
  - o motivo do encaminhamento está no evento `precisa_de_pessoa`. A lista de motivos está acima, e a administração vai precisar de um nome em português para cada um;
  - `texto_descartado`, no evento `ia_respondeu`, marca as respostas cujo texto não apareceu.
- M5: o `contexto` já vai com `tela` e `erro` quando a conversa tem esses dados, e o SERPIA já os usa.

## Diferenças em relação à documentação

- **Arquitetura, motivos do `ia_falhou`.** A lista tinha `erro`, `tempo_limite`, `resposta_invalida`, `sem_ia`, `reinicio` e `sem_resposta`. Ganhou `fora_do_ar` e `credencial_recusada`. A Arquitetura foi atualizada.
- **ADR-007, item 3.** O SERPIA devolve mais motivos do que o item citava (lista acima). A Arquitetura passou a listar todos.
- **Milestones, bloqueio do M2.** O bloqueio era a pasta `Projeto/` do SERPIA. Foi resolvido com os arquivos enviados pela Helena.

## Para a documentação

- **Decisão técnica** (candidata a ADR ou complemento do ADR-007): a barreira contra WhatsApp e telefone nos dois lados, com o motivo `contato_externo`, e a lista de motivos do SERPIA como parte do contrato.
- **Decisão técnica:** a configuração das IAs é conferida ao subir. Fora da máquina, o endereço precisa ser `https`; a credencial precisa ter 32 caracteres ou mais; IA simulada é proibida em produção.
- **Lacuna:** o ADR-007 não diz o que acontece quando o SERPIA responde 401 ou 403 (credencial errada). Hoje é uma falha comum para a pessoa ("Tentar de novo"), com motivo `credencial_recusada`. Vale decidir se a administração deve alertar (M4).
- **Texto a revisar (QA-003):** quando a resposta traz uma orientação e também precisa de pessoa (certificado, extrato, medida de referência, nota aguardando), a janela mostra a orientação e, logo depois, "Não consegui resolver isso por aqui...". Depois de uma orientação útil, "não consegui resolver" soa contraditório. Uma alternativa: um segundo texto de encaminhamento para esses casos, como "Para concluir, fale com o nosso suporte pelo atendimento, no balão do canto da tela."
- **Pendência:** repetir a verificação com o código do SERP antes do piloto.

## Adendo de 09/12/2026 — textos e resumo para o suporte

Feito depois da entrega do M2, a pedido da Helena.

O que há de novo no sistema:
- Os textos da janela foram revisados pela Helena e ficam todos na configuração (`Chat:Textos`), inclusive as recusas que estavam no código.
- O encaminhamento tem um texto por motivo e, depois de uma orientação do Sidinho, um complemento.
- No último encaminhamento da conversa, a janela oferece o resumo para o suporte: "Enviar pelo WhatsApp" (`wa.me` com o resumo escrito) e "Copiar resumo".
- O SERPIA segue as diretrizes de comunicação do Sidinho e, no canal do webchat, recebe a identidade do Sidinho.

O que foi construído:
- `Conversas/Encaminhamento.cs`: texto pelo motivo (`Texto`), resumo (`Resumo`), link (`LinkDoWhatsApp`) e conferência do número (`NumeroValido`).
- `Configuracao/Opcoes.cs`: `Chat:WhatsAppDoSuporte`, `Chat:Textos` completo, `Encaminhamentos` e `ResumoParaSuporte`. `Program.cs` confere o número ao subir.
- O estado da janela leva `suporte` no último encaminhamento e os textos novos em `textos`. A janela mostra o convite, o link, o botão de copiar (área de transferência, cópia pela seleção, texto selecionado) e o aviso.
- `RespondedorDePerguntas` grava o encaminhamento com `Encaminhamento.Texto`. A IA simulada aceita `[motivo:<motivo>]`; `[pessoa]` usa o motivo `certificado_digital`.
- SERPIA: `PromptSistema.DiretrizesDeComunicacao` (prompt dos dois canais e reescritas) e `PromptSistema.IdentidadeDoSidinho` (só no webchat).
- Testes: `EncaminhamentoTests.cs` (motivos, complemento, resumo, link, número, configuração inválida) e os testes existentes passaram a comparar com `Chat:Textos`. No SERPIA, a identidade só no webchat e as diretrizes no prompt.

Para o próximo milestone:
- M3: o quadro do `sinc.js` precisa de `allow="clipboard-write"`; sem ele, o "Copiar resumo" cai na cópia manual.
- M4: a administração precisa da busca pelo protocolo (RN-AD-03): é com ele que o suporte acha a conversa do resumo.

Para a documentação:
- Registrado nesta mesma entrega: Especificação v1.3, ADR-011, QA-003 atualizada e QA-007 (telefone e API do WhatsApp, fora do piloto).
- Os textos do resumo para o suporte (convite, botões, avisos e modelo) foram escritos na construção e esperam a revisão da Helena (QA-003).

