/*
 * Janela do Sidinho (Especificação 5). Roda num quadro dentro do painel do SINC.
 *
 * Mensagens com quem abriu o quadro (o sinc.js, ou a página de teste em desenvolvimento):
 *   janela -> pai: { tipo: 'webchat:pronta' }, { tipo: 'webchat:pedir-passe' }, { tipo: 'webchat:minimizar' }
 *   pai -> janela: { tipo: 'sinc:passe', passe }, { tipo: 'sinc:sem-passe' }, { tipo: 'sinc:visivel', visivel }
 *
 * O passe fica só na memória e vai no cabeçalho Authorization (ADR-004). Sem cookie. Tudo vira texto (RN-CV-06).
 * ES2017 e nada além do que o Safari anterior à 16.4 tem.
 */
(function () {
  'use strict';

  // Reservas para antes do primeiro estado; depois valem os textos da configuração (Chat:Textos).
  var TEXTO_INDISPONIVEL = 'Estou indisponível no momento. Caso precise de ajuda, utilize o balão de atendimento no canto da tela.';
  var TEXTO_FALHA_DE_REDE = 'Não foi possível conectar ao Sidinho. Verifique sua conexão e tente novamente.';
  var ESPERA_DO_PASSE_MS = 15000;
  var MARGEM_DO_PASSE_MS = 60000;

  var parametros = new URLSearchParams(window.location.search);
  document.documentElement.setAttribute('data-tema', parametros.get('tema') === 'escuro' ? 'escuro' : 'claro');

  var el = {
    conversa: document.getElementById('conversa'),
    carregando: document.getElementById('carregando'),
    indisponivel: document.getElementById('indisponivel'),
    textoIndisponivel: document.getElementById('texto-indisponivel'),
    recarregar: document.getElementById('recarregar'),
    rodape: document.getElementById('rodape'),
    aviso: document.getElementById('aviso'),
    caixa: document.getElementById('caixa'),
    texto: document.getElementById('texto'),
    enviar: document.getElementById('enviar'),
    nova: document.getElementById('nova-conversa'),
    minimizar: document.getElementById('minimizar')
  };

  var estado = null;          // EstadoDaJanela devolvido pela API
  var desenhado = '';         // o que já está na tela, para não redesenhar à toa
  var enviandoTexto = null;   // pergunta que acabou de sair e ainda não voltou do servidor
  var ocupado = false;        // uma ação em andamento (enviar, avaliar, tentar de novo, nova conversa)
  var ultimoEnvio = null;     // { texto, chave }: o mesmo texto reenviado depois de falha de rede usa a mesma chave
  var visivelNoPai = true;    // o quadro é criado quando a pessoa abre a janela
  var consulta = null;        // temporizador da consulta curta
  var avisoDeDemora = null;   // temporizador que troca "digitando…" pelo texto de demora
  var pendenteDesde = null;   // hora local (ms) em que a pergunta pendente foi enviada

  // ---------- Passe ----------

  var passe = null;
  var passeVenceEm = 0;
  var pedidoDePasse = null;   // { numero, resolvers }
  var numeroDoPedido = 0;

  function paraOPai(mensagem) {
    if (window.parent === window) return;
    // Só pedidos, nunca dados: o destino pode ser qualquer ERP.
    window.parent.postMessage(mensagem, '*');
  }

  function vencimento(jwt) {
    try {
      var meio = jwt.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
      while (meio.length % 4) meio += '=';
      var dados = JSON.parse(window.atob(meio));
      return typeof dados.exp === 'number' ? dados.exp * 1000 : 0;
    } catch (e) {
      return 0;
    }
  }

  function terminarPedidoDePasse(valor) {
    if (!pedidoDePasse) return;
    var resolvers = pedidoDePasse.resolvers;
    pedidoDePasse = null;
    resolvers.forEach(function (resolver) { resolver(valor); });
  }

  function pedirPasse() {
    return new Promise(function (resolver) {
      if (pedidoDePasse) {
        pedidoDePasse.resolvers.push(resolver);
        return;
      }
      if (window.parent === window) {
        resolver(null);
        return;
      }
      var numero = ++numeroDoPedido;
      pedidoDePasse = { numero: numero, resolvers: [resolver] };
      paraOPai({ tipo: 'webchat:pedir-passe' });
      window.setTimeout(function () {
        if (pedidoDePasse && pedidoDePasse.numero === numero) terminarPedidoDePasse(null);
      }, ESPERA_DO_PASSE_MS);
    });
  }

  function obterPasse() {
    if (passe && Date.now() < passeVenceEm - MARGEM_DO_PASSE_MS) return Promise.resolve(passe);
    return pedirPasse();
  }

  window.addEventListener('message', function (evento) {
    if (evento.source !== window.parent) return;
    var dados = evento.data;
    if (!dados || typeof dados !== 'object' || typeof dados.tipo !== 'string') return;

    if (dados.tipo === 'sinc:passe' && typeof dados.passe === 'string' && dados.passe.length < 4096) {
      passe = dados.passe;
      passeVenceEm = vencimento(passe);
      terminarPedidoDePasse(passe);
    } else if (dados.tipo === 'sinc:sem-passe') {
      passe = null;
      terminarPedidoDePasse(null);
    } else if (dados.tipo === 'sinc:visivel') {
      var antes = visivelNoPai;
      visivelNoPai = dados.visivel === true;
      if (visivelNoPai && !antes) atualizar();
      else programarConsulta();
    }
  });

  // ---------- API ----------

  function ErroDaApi(status, codigo, detalhe) {
    this.status = status;
    this.codigo = codigo || '';
    this.detalhe = detalhe || '';
  }

  function chamar(metodo, caminho, corpo, jaRenovou) {
    return obterPasse().then(function (atual) {
      if (!atual) throw new ErroDaApi(503, 'sem_passe', '');

      var opcoes = {
        method: metodo,
        headers: { 'Authorization': 'Bearer ' + atual, 'Accept': 'application/json' },
        credentials: 'omit',
        cache: 'no-store'
      };
      if (corpo !== undefined) {
        opcoes.headers['Content-Type'] = 'application/json';
        opcoes.body = JSON.stringify(corpo);
      }

      return window.fetch(caminho, opcoes).then(function (resposta) {
        if (resposta.status === 401 && !jaRenovou) {
          // Passe vencido ou recusado: pede outro uma vez.
          passe = null;
          return chamar(metodo, caminho, corpo, true);
        }
        return resposta.text().then(function (texto) {
          var dados = null;
          try { dados = texto ? JSON.parse(texto) : null; } catch (e) { dados = null; }
          if (resposta.ok) return dados;
          throw new ErroDaApi(resposta.status, dados && dados.codigo, dados && dados.detail);
        });
      }, function () {
        throw new ErroDaApi(0, 'rede', textoFalhaDeRede());
      });
    });
  }

  function falhaGeral(erro) {
    return erro instanceof ErroDaApi && (erro.status === 401 || erro.status === 503 || erro.codigo === 'sem_passe');
  }

  // ---------- Ações ----------

  function atualizar() {
    return chamar('GET', '/api/v1/conversa').then(receber, function (erro) {
      if (falhaGeral(erro) || !estado) mostrarIndisponivel(erro);
      else programarConsulta(); // falha passageira na consulta curta: tenta na próxima volta
    });
  }

  function receber(novo) {
    if (!novo) return;
    estado = novo;
    esconderIndisponivel();
    desenhar();
    programarConsulta();
  }

  function novaChave() {
    if (window.crypto && typeof window.crypto.randomUUID === 'function') return window.crypto.randomUUID();
    var bytes = new Uint8Array(16);
    window.crypto.getRandomValues(bytes);
    bytes[6] = (bytes[6] & 0x0f) | 0x40;
    bytes[8] = (bytes[8] & 0x3f) | 0x80;
    var hex = Array.prototype.map.call(bytes, function (b) { return (b + 0x100).toString(16).slice(1); }).join('');
    return hex.slice(0, 8) + '-' + hex.slice(8, 12) + '-' + hex.slice(12, 16) + '-' + hex.slice(16, 20) + '-' + hex.slice(20);
  }

  function enviar() {
    var texto = el.texto.value.replace(/^\s+|\s+$/g, '');
    if (!texto || ocupado || aguardando()) return;

    var chave = ultimoEnvio && ultimoEnvio.texto === texto ? ultimoEnvio.chave : novaChave();
    ultimoEnvio = { texto: texto, chave: chave };
    enviandoTexto = texto;
    el.texto.value = '';
    ajustarAltura();
    mostrarAviso('');
    executar(chamar('POST', '/api/v1/conversa/mensagens', { texto: texto, chaveDeEnvio: chave }).then(function (novo) {
      ultimoEnvio = null;
      return novo;
    }, function (erro) {
      // A mensagem volta para a caixa, para a pessoa corrigir e enviar de novo.
      el.texto.value = texto;
      ajustarAltura();
      throw erro;
    }));
  }

  function avaliar(id, valor) {
    executar(chamar('POST', '/api/v1/conversa/mensagens/' + id + '/avaliacao', { avaliacao: valor }));
  }

  function tentarDeNovo(id) {
    executar(chamar('POST', '/api/v1/conversa/mensagens/' + id + '/tentar-de-novo', {}));
  }

  function novaConversa() {
    mostrarAviso('');
    executar(chamar('POST', '/api/v1/conversa/nova', {}));
  }

  function executar(promessa) {
    ocupado = true;
    desenhar();
    promessa.then(function (novo) {
      ocupado = false;
      enviandoTexto = null;
      receber(novo);
      if (!aguardando()) focarCaixa();
    }, function (erro) {
      ocupado = false;
      enviandoTexto = null;
      if (falhaGeral(erro)) {
        mostrarIndisponivel(erro);
        return;
      }
      mostrarAviso(erro instanceof ErroDaApi && erro.detalhe ? erro.detalhe : textoFalhaDeRede());
      if (erro instanceof ErroDaApi && (erro.status === 404 || erro.status === 409)) atualizar();
      else desenhar();
    });
  }

  // ---------- Consulta curta (ADR-006) ----------

  function aguardando() {
    return !!(estado && estado.conversa && estado.conversa.aguardandoResposta);
  }

  function janelaVisivel() {
    return visivelNoPai && document.visibilityState !== 'hidden';
  }

  function programarConsulta() {
    if (consulta) {
      window.clearTimeout(consulta);
      consulta = null;
    }
    if (!aguardando() || !janelaVisivel()) return;
    consulta = window.setTimeout(function () {
      consulta = null;
      if (aguardando() && janelaVisivel()) atualizar();
    }, Math.max(500, estado.consultaACadaMs || 2500));
  }

  document.addEventListener('visibilitychange', function () {
    if (janelaVisivel() && estado) atualizar();
    else programarConsulta();
  });

  // ---------- Desenho ----------

  function no(tag, classe, texto) {
    var elemento = document.createElement(tag);
    if (classe) elemento.className = classe;
    if (texto !== undefined) elemento.textContent = texto;
    return elemento;
  }

  function textoComLinks(texto) {
    var fragmento = document.createDocumentFragment();
    window.WebchatTexto.partes(texto).forEach(function (parte) {
      if (parte.link) {
        var link = no('a', '', parte.texto);
        link.href = parte.link;
        link.target = '_blank';
        link.rel = 'noopener noreferrer';
        fragmento.appendChild(link);
      } else {
        fragmento.appendChild(document.createTextNode(parte.texto));
      }
    });
    return fragmento;
  }

  function mensagem(quem, texto, classeExtra) {
    var bloco = no('div', 'mensagem ' + quem + (classeExtra ? ' ' + classeExtra : ''));
    var balao = no('div', 'balao');
    balao.appendChild(textoComLinks(texto));
    bloco.appendChild(balao);
    return bloco;
  }

  function digitando() {
    var demorou = pendenteDesde !== null && Date.now() - pendenteDesde >= estado.segundosParaAvisoDeDemora * 1000;
    return mensagem('sidinho', demorou ? estado.textos.demora : 'digitando…', 'digitando');
  }

  function avaliacao(m) {
    var linha = no('div', 'depois-do-balao');
    linha.appendChild(no('span', 'pergunta-avaliacao', 'Isso ajudou?'));
    [['ajudou', 'Sim'], ['nao_ajudou', 'Não']].forEach(function (opcao) {
      var botao = no('button', 'botao-avaliacao', opcao[1]);
      botao.type = 'button';
      botao.setAttribute('aria-pressed', m.avaliacao === opcao[0] ? 'true' : 'false');
      botao.disabled = !!m.avaliacao || ocupado;
      botao.addEventListener('click', function () { avaliar(m.id, opcao[0]); });
      linha.appendChild(botao);
    });
    return linha;
  }

  // ADR-011: no último encaminhamento, o resumo para o suporte, pelo WhatsApp ou copiado para o balão de atendimento.
  function suporte(dados) {
    var caixa = no('div', 'suporte');
    caixa.appendChild(no('p', 'suporte-convite', estado.textos.conviteDoResumo));
    var acoes = no('div', 'suporte-acoes');
    if (dados.linkWhatsApp && dados.linkWhatsApp.indexOf('https://wa.me/') === 0) {
      var link = no('a', 'botao botao-link', estado.textos.botaoWhatsApp);
      link.href = dados.linkWhatsApp;
      link.target = '_blank';
      link.rel = 'noopener noreferrer';
      acoes.appendChild(link);
    }
    var copiar = no('button', 'botao-secundario', estado.textos.botaoCopiar);
    copiar.type = 'button';
    var aviso = no('p', 'suporte-aviso');
    aviso.setAttribute('role', 'status');
    copiar.addEventListener('click', function () { copiarResumo(dados.resumo, caixa, aviso, copiar); });
    acoes.appendChild(copiar);
    caixa.appendChild(acoes);
    caixa.appendChild(aviso);
    return caixa;
  }

  // Área de transferência; no quadro de outro site ela pode ser negada: tenta a cópia pela seleção e, por último,
  // mostra o texto selecionado para a pessoa copiar.
  function copiarResumo(texto, caixa, aviso, botao) {
    function copiou() {
      aviso.textContent = estado.textos.resumoCopiado;
      mostrarNaConversa(aviso);
    }
    function manual() {
      aviso.textContent = estado.textos.copieManualmente;
      var area = caixa.querySelector('textarea');
      if (!area) {
        area = no('textarea', 'suporte-texto');
        area.readOnly = true;
        area.rows = 6;
        area.value = texto;
        area.setAttribute('aria-label', estado.textos.botaoCopiar);
        caixa.appendChild(area);
      }
      mostrarNaConversa(area);
      area.focus();
      area.select();
    }
    function pelaSelecao() {
      if (copiarPelaSelecao(texto)) { botao.focus(); copiou(); } else { manual(); }
    }
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(texto).then(copiou, pelaSelecao);
    } else {
      pelaSelecao();
    }
  }

  // Rola a conversa só o bastante para o elemento aparecer inteiro (sem rolar a página do ERP).
  function mostrarNaConversa(elemento) {
    var falta = elemento.getBoundingClientRect().bottom - el.conversa.getBoundingClientRect().bottom;
    if (falta > 0) el.conversa.scrollTop += falta + 8;
  }

  function copiarPelaSelecao(texto) {
    var area = document.createElement('textarea');
    area.value = texto;
    area.setAttribute('readonly', '');
    area.style.position = 'fixed';
    area.style.top = '-1000px';
    document.body.appendChild(area);
    area.select();
    var copiou = false;
    try { copiou = document.execCommand('copy'); } catch (e) { copiou = false; }
    document.body.removeChild(area);
    return copiou;
  }

  function textoFalhaDeRede() {
    return (estado && estado.textos.falhaDeConexao) || TEXTO_FALHA_DE_REDE;
  }

  function falha(m) {
    var bloco = mensagem('sidinho', estado.textos.falha, 'falha');
    if (m.podeTentarDeNovo) {
      var linha = no('div', 'depois-do-balao');
      var botao = no('button', 'botao-secundario', 'Tentar de novo');
      botao.type = 'button';
      botao.disabled = ocupado;
      botao.addEventListener('click', function () { tentarDeNovo(m.id); });
      linha.appendChild(botao);
      bloco.appendChild(linha);
    }
    return bloco;
  }

  function acompanharPendente() {
    var pendente = null;
    if (estado && estado.conversa) {
      estado.conversa.mensagens.forEach(function (m) { if (m.situacao === 'pendente') pendente = m; });
    }
    if (!pendente) {
      pendenteDesde = enviandoTexto !== null ? (pendenteDesde || Date.now()) : null;
    } else {
      var segundo = Date.now() - (pendente.pendenteHaSegundos || 0) * 1000;
      pendenteDesde = pendenteDesde === null ? segundo : Math.min(pendenteDesde, segundo);
    }

    if (avisoDeDemora) {
      window.clearTimeout(avisoDeDemora);
      avisoDeDemora = null;
    }
    if (pendenteDesde !== null && estado) {
      var falta = pendenteDesde + estado.segundosParaAvisoDeDemora * 1000 - Date.now();
      if (falta > 0) avisoDeDemora = window.setTimeout(function () { desenhado = ''; desenhar(); }, falta + 50);
    }
  }

  function desenhar() {
    if (!estado) return;
    acompanharPendente();

    // O tempo de espera muda a cada consulta; fica fora da comparação para não redesenhar a cada volta.
    var assinatura = JSON.stringify([estado, enviandoTexto, ocupado,
      pendenteDesde !== null && Date.now() - pendenteDesde >= estado.segundosParaAvisoDeDemora * 1000],
      function (chave, valor) { return chave === 'pendenteHaSegundos' ? undefined : valor; });
    var bloqueada = ocupado || aguardando() || enviandoTexto !== null;
    el.texto.disabled = bloqueada;
    el.enviar.disabled = bloqueada;
    el.nova.disabled = ocupado || aguardando() || enviandoTexto !== null || !estado.conversa;
    if (assinatura === desenhado) return;
    desenhado = assinatura;

    var pertoDoFim = el.conversa.scrollHeight - el.conversa.scrollTop - el.conversa.clientHeight < 80;
    var lista = document.createDocumentFragment();
    var conversa = estado.conversa;

    if (!conversa) {
      lista.appendChild(mensagem('sidinho', estado.saudacao));
    } else {
      conversa.mensagens.forEach(function (m) {
        if (m.remetente === 'pessoa') {
          lista.appendChild(mensagem('pessoa', m.texto));
          if (m.situacao === 'pendente') lista.appendChild(digitando());
          else if (m.situacao === 'falhou') lista.appendChild(falha(m));
        } else {
          var bloco = mensagem('sidinho', m.texto, m.tipo);
          if (m.avaliavel) bloco.appendChild(avaliacao(m));
          if (m.suporte) bloco.appendChild(suporte(m.suporte));
          lista.appendChild(bloco);
        }
      });
    }

    if (enviandoTexto !== null) {
      lista.appendChild(mensagem('pessoa', enviandoTexto));
      lista.appendChild(digitando());
    }

    while (el.conversa.firstChild) el.conversa.removeChild(el.conversa.firstChild);
    el.conversa.appendChild(lista);
    if (pertoDoFim || enviandoTexto !== null) el.conversa.scrollTop = el.conversa.scrollHeight;
  }

  function mostrarAviso(texto) {
    el.aviso.textContent = texto;
    el.aviso.hidden = !texto;
  }

  function mostrarIndisponivel(erro) {
    var texto = (erro && erro.status === 503 && erro.detalhe) || (estado && estado.textos.indisponivel) || TEXTO_INDISPONIVEL;
    el.textoIndisponivel.textContent = texto;
    el.indisponivel.hidden = false;
    el.conversa.hidden = true;
    el.rodape.hidden = true;
    el.nova.disabled = true;
    if (consulta) window.clearTimeout(consulta);
    consulta = null;
  }

  function esconderIndisponivel() {
    el.indisponivel.hidden = true;
    el.conversa.hidden = false;
    el.rodape.hidden = false;
  }

  function focarCaixa() {
    if (janelaVisivel() && !el.texto.disabled) el.texto.focus();
  }

  function ajustarAltura() {
    el.texto.style.height = 'auto';
    el.texto.style.height = Math.min(el.texto.scrollHeight + 2, 120) + 'px';
  }

  // ---------- Eventos da tela ----------

  el.caixa.addEventListener('submit', function (evento) {
    evento.preventDefault();
    enviar();
  });

  el.texto.addEventListener('keydown', function (evento) {
    // Enter envia; Shift+Enter quebra a linha.
    if (evento.key === 'Enter' && !evento.shiftKey && !evento.isComposing) {
      evento.preventDefault();
      enviar();
    }
  });

  el.texto.addEventListener('input', function () {
    ajustarAltura();
    if (!el.aviso.hidden) mostrarAviso('');
  });

  el.nova.addEventListener('click', novaConversa);
  el.minimizar.addEventListener('click', function () { paraOPai({ tipo: 'webchat:minimizar' }); });
  el.recarregar.addEventListener('click', function () {
    el.textoIndisponivel.textContent = 'Carregando…';
    passe = null;
    atualizar().then(focarCaixa);
  });

  // ---------- Início ----------

  paraOPai({ tipo: 'webchat:pronta' });
  atualizar().then(function () {
    if (el.carregando.parentNode) el.carregando.parentNode.removeChild(el.carregando);
    focarCaixa();
  });
})();
