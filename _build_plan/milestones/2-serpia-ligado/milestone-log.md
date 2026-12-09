# M2 — SERPIA ligado: registro da entrega

Em construção desde 09/12/2026. A parte do webchat está pronta, no repositório `webchat`, branch `claude/eloquent-turing-c59y3q`. A parte do SERPIA está parada: a pasta `src/AgenteSuporte.Api/Projeto/` não está no repositório `serpia` (só existe a branch `master`, com um commit), e sem ela o SERPIA não compila (ADR-007, item 1). Os arquivos `ProjetoService`, `BuscaTextoService` e `GitService` foram pedidos à Helena.

## O que há de novo no sistema

- O webchat já sabe chamar o SERPIA de verdade, pelo servidor, com a credencial do webchat. Por enquanto foi testado contra um SERPIA simulado, no mesmo contrato.
- Tudo o que a IA devolve fica guardado com a resposta: classificação, confiança, passos, evidências e métricas. A administração (M4) vai mostrar isso.
- Pedido de atendente e xingamento chegam do SERPIA com "precisa de pessoa" e o motivo. A janela mostra só o texto do webchat: "Não consegui resolver isso por aqui. Fale com o nosso suporte pelo atendimento, no balão do canto da tela."
- Se algum texto da IA ainda mandar para o WhatsApp ou para um telefone, a janela não mostra esse texto: aparece só o encaminhamento do webchat.
- SERPIA desligado: a janela mostra "Não consegui responder agora. Tente de novo em alguns minutos." e o botão "Tentar de novo". Quando o SERPIA volta, o botão traz a resposta.
- A falha fica registrada com o motivo: fora do ar, credencial recusada, erro, tempo limite ou resposta fora do contrato.

## O que foi construído (webchat)

| Arquivo | Conteúdo |
|---|---|
| `src/Webchat.Api/Ia/ClienteHttpDeIa.cs` | Cliente HTTP do contrato do ADR-007: `POST` no `Endereco`, `Authorization: Bearer <Credencial>`, corpo `{ pergunta, historico, contexto }`. Conexão recusada ou que não abre em 10 s vira `FalhaDaIa` `fora_do_ar`; 401 e 403 viram `credencial_recusada`; outro erro HTTP vira `erro` com o status. `MotivosDeFalha` reúne os motivos do evento `ia_falhou` |
| `src/Webchat.Api/Ia/CatalogoDeIas.cs` | `FabricaDeClientesDeIa` cria a IA simulada ou o cliente HTTP. O catálogo aceita IA de verdade com endereço e credencial (`IaOptions.Completa`). `ValidacaoDasIas` confere a seção `Ias` ao subir |
| `src/Webchat.Api/Ia/ContratoDaIa.cs` | `RespostaDaIa.Ler` descarta texto que cita WhatsApp ou telefone (`CitaContatoExterno`) e marca `TextoDescartado` |
| `src/Webchat.Api/Configuracao/Opcoes.cs` | `IaOptions.TemEndereco` e `Completa` |
| `src/Webchat.Api/Trabalho/RespondedorDePerguntas.cs` | Grava o motivo da `FalhaDaIa` e o `status_http` no evento `ia_falhou`; `texto_descartado` no evento `ia_respondeu`; aviso no log (sem texto) quando um texto é descartado |
| `src/Webchat.Api/Program.cs` | `HttpClient` nomeado `ia`: sem tempo limite próprio (o do trabalhador vale), sem redirecionamento, 10 s para conectar, resposta de até 4 MB. Validação da seção `Ias` ao subir |
| `src/Webchat.Api/appsettings.json` | `System.Net.Http.HttpClient` em Warning |
| `tools/SerpiaSimulada/` | SERPIA simulado (porta 5080): `POST /api/chat` exige a credencial do webchat (401 sem ela), responde com a `IaSimulada` do webchat (os mesmos comandos na pergunta) e imita dois desvios fixos do SERPIA: pedido de atendente (`pedido_de_suporte`) e xingamento (`xingamento`), com texto vazio. `GET /api/saude`. Não é publicado |
| `tests/Webchat.Tests/Infra/SerpiaFalsa.cs` | SERPIA falso num servidor HTTP da própria máquina (porta livre), que registra o que o webchat mandou |
| `tests/Webchat.Tests/SerpiaTests.cs` | 29 testes: o pedido HTTP (caminho, credencial, tipo, corpo só com pergunta, histórico e contexto, nada da pessoa nem do passe); o resultado inteiro guardado; histórico no contrato; encaminhamento com o motivo; texto com WhatsApp ou telefone descartado; 401, 403, 500 e 502; SERPIA desligado e religado com "Tentar de novo"; resposta fora do contrato; log sem texto nem credencial; validação da configuração; o reconhecimento de contato externo |

Nenhuma rota nova e nenhuma migração.

Testes:
- **.NET.** 81 testes (52 do M1 e 29 novos).
- **Node.** 7 testes de `texto.js`.
- **Navegador.** A verificação foi feita com Playwright, com o SERPIA simulado na porta 5080 e o webchat apontando para ele por HTTP. Todos os itens passaram:
  - pergunta de navegação respondida;
  - resultado guardado com classificação, confiança, passos, evidências e métricas;
  - "Quero falar com um atendente" e "Esse sistema é uma porcaria" mostram o encaminhamento do webchat, com os motivos `pedido_de_suporte` e `xingamento`;
  - nenhum texto da janela cita WhatsApp ou telefone;
  - SERPIA desligado: falha, "Tentar de novo" e motivo `fora_do_ar`;
  - SERPIA religado: "Tentar de novo" traz a resposta;
  - o log do webchat não tem texto de conversa nem a credencial.

## Falta (SERPIA)

Depende dos arquivos da pasta `Projeto/`. No repositório `serpia`:
- ADR-007, item 1: versionar `src/AgenteSuporte.Api/Projeto/` e trocar `projeto/` por `/projeto/` no `.gitignore`.
- Item 2: exigir a credencial do webchat no `/api/chat`.
- Item 3: `motivoEncaminhamento` em todo encaminhamento. São os desvios de xingamento, exaltação, repetição, pedido de suporte, andamento de demanda, fora do escopo (jurídico ou comercial), medida de referência, certificado, extrato bancário e nota aguardando. Também a baixa confiança (`RespostaSemConfirmacaoService.Aplicar`), os validadores e o orientador de filtros.
- Item 4: nos textos devolvidos ao webchat, nada de WhatsApp nem telefone. Sem orientação, `respostaFuncional` vem vazia; com orientação (certificado, extrato, medida de referência, nota aguardando), só a orientação.
- Item 5: aceitar o `contexto` (`sistema`, `tela`, `erro`).
- Item 6: acessível só ao webchat. Na máquina, isso vem da credencial; o resto é implantação (M6).
- `/api/chat` devolvendo o resultado inteiro (passos e métricas) para o webchat.
- Testes do SERPIA a partir de um clone limpo; documentação do SERPIA.

O SERPIA de verdade só roda com uma cópia do código do SERP e a chave do modelo. Se não estiverem disponíveis, os itens acima são verificados pelos testes do próprio SERPIA, e a janela continua verificada contra o SERPIA simulado.

## Decisões tomadas que a documentação não previa

- **Motivos novos no evento `ia_falhou`:** `fora_do_ar` (não conectou), `credencial_recusada` (HTTP 401 ou 403) e `status_http` nos dados. Com eles, a administração e o log mostram se o problema é o SERPIA parado ou a credencial errada. `erro` continua para as outras respostas de erro.
- **Barreira do webchat contra WhatsApp e telefone.** A Especificação põe a regra na IA (RN-IA-05). O SERPIA tem o WhatsApp em muitos lugares (desvios fixos, validadores, orientador de filtros), e um texto esquecido levaria a pessoa para fora do webchat. Por isso o webchat também confere:
  - o que ele procura: o nome WhatsApp, o link `wa.me` e números com DDD entre parênteses ou com o 55;
  - a palavra "telefone" sozinha não conta, porque o SERP tem campos com esse nome;
  - texto que cita contato externo não aparece; vale o encaminhamento, com o motivo da IA ou `contato_externo`;
  - o resultado guardado continua como veio.

  Registrado na Especificação v1.2.
- **Configuração conferida ao subir.** O webchat não sobe nestes casos:
  - IA de verdade sem endereço ou sem credencial;
  - fora do desenvolvimento, endereço `http` que não seja da própria máquina, ou credencial com menos de 32 caracteres;
  - IA simulada em produção.

  Antes, uma IA configurada pela metade só deixava o sistema "sem IA" (janela indisponível), sem aviso.
- **Sem redirecionamento na chamada à IA**, para a credencial não seguir para outro endereço. **Conexão em até 10 segundos:** um SERPIA parado não segura a pessoa até o tempo limite de 200 segundos.
- **SERPIA simulado como projeto à parte** (`tools/SerpiaSimulada`), e não como rota da página de teste. Assim ele pode ser desligado sozinho, como o SERPIA de verdade, e usa a mesma porta (5080). Ele reaproveita, por link de arquivo, o contrato e a IA simulada do webchat.

## O que o próximo milestone precisa saber

- Para usar o SERPIA (simulado ou de verdade) em desenvolvimento, o `appsettings.Local.json` do webchat leva:
  `{ "Ias": { "serp": { "Simulada": false, "Endereco": "http://localhost:5080/api/chat", "Credencial": "<a mesma do SERPIA>" } } }`.
  Sem isso, o webchat continua com a IA simulada dentro dele.
- Em produção, a credencial vai em `Ias__serp__Credencial` e o endereço precisa ser `https` (ou `http://127.0.0.1`, se o SERPIA rodar no mesmo servidor: QA-001).
- M4 (administração): o caminho da IA está em `mensagens.resultado_ia`:
  - na resposta, quando há texto da IA;
  - no encaminhamento, quando não há texto.

  O motivo do encaminhamento está no evento `precisa_de_pessoa`. `texto_descartado` no evento `ia_respondeu` marca as respostas cujo texto não apareceu.
- M5: o `contexto` já vai com `tela` e `erro` quando a conversa tem esses dados. O SERPIA precisa aceitá-lo (item 5 acima).

## Diferenças em relação à documentação

- A Arquitetura listava os motivos `erro`, `tempo_limite`, `resposta_invalida`, `sem_ia`, `reinicio` e `sem_resposta`. Ganhou `fora_do_ar` e `credencial_recusada`. A Arquitetura foi atualizada.

## Para a documentação

- Decisão técnica (candidata a ADR ou complemento do ADR-007): o webchat descarta texto da IA com WhatsApp ou telefone (barreira além da regra da IA), com motivo `contato_externo`.
- Decisão técnica: configuração das IAs conferida ao subir (endereço `https` fora da máquina, credencial de 32 caracteres ou mais, IA simulada proibida em produção).
- Lacuna: o ADR-007 não diz o que acontece quando o SERPIA responde 401 ou 403 (credencial errada). Hoje é uma falha comum para a pessoa ("Tentar de novo"), com motivo `credencial_recusada`. Vale decidir se a administração deve alertar (M4).
- Bloqueio: o repositório `serpia` não compila a partir de um clone; os arquivos da pasta `Projeto/` estão só na máquina de quem os escreveu.
