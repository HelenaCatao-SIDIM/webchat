/*
 * Faz o papel do sinc.js na página de teste: bolinha, X, quadro da janela e entrega do passe.
 * O pedido do passe vai para /dev/passe, que emite como o SINC emitirá (M3).
 */
(function () {
  'use strict';

  var sidinho = document.getElementById('sidinho');
  var quadro = document.getElementById('quadro');
  var bolinha = document.getElementById('bolinha');
  var esconder = document.getElementById('esconder');
  var iframe = null;
  var aberta = false;

  function configuracao() {
    return {
      pessoa: document.getElementById('pessoa').value,
      cliente: document.getElementById('cliente').value,
      sistema: document.getElementById('sistema').value,
      passe: document.getElementById('passe').value,
      tema: document.getElementById('tema').value
    };
  }

  function paraAJanela(mensagem) {
    if (iframe && iframe.contentWindow) iframe.contentWindow.postMessage(mensagem, window.location.origin);
  }

  function entregarPasse() {
    var c = configuracao();
    if (c.passe === 'recusado') {
      paraAJanela({ tipo: 'sinc:sem-passe' });
      return;
    }
    var validade = c.passe === 'vencido' ? -120 : c.passe === 'curto' ? 70 : 600;
    fetch('/dev/passe', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        sistema: c.sistema,
        tenantId: c.cliente,
        externalUserId: c.pessoa,
        validadeSegundos: validade,
        adulterado: c.passe === 'adulterado'
      })
    }).then(function (r) { return r.json(); }).then(function (dados) {
      paraAJanela({ tipo: 'sinc:passe', passe: dados.passe });
    }, function () {
      paraAJanela({ tipo: 'sinc:sem-passe' });
    });
  }

  window.addEventListener('message', function (evento) {
    if (!iframe || evento.source !== iframe.contentWindow || evento.origin !== window.location.origin) return;
    var dados = evento.data || {};
    if (dados.tipo === 'webchat:pedir-passe') entregarPasse();
    else if (dados.tipo === 'webchat:minimizar') fechar();
  });

  function criarQuadro() {
    var c = configuracao();
    iframe = document.createElement('iframe');
    iframe.title = 'Sidinho';
    // O sinc.js faz o mesmo (M3): sem isso, a janela não usa a área de transferência no quadro de outro site.
    iframe.setAttribute('allow', 'clipboard-write');
    iframe.src = '/janela/?sistema=' + encodeURIComponent(c.sistema) + '&tema=' + encodeURIComponent(c.tema);
    quadro.appendChild(iframe);
  }

  function abrir() {
    // A janela só é carregada no primeiro clique (RN-BO-05).
    if (!iframe) criarQuadro();
    quadro.hidden = false;
    aberta = true;
    bolinha.setAttribute('aria-expanded', 'true');
    bolinha.setAttribute('aria-label', 'Fechar o Sidinho');
    paraAJanela({ tipo: 'sinc:visivel', visivel: true });
  }

  function fechar() {
    quadro.hidden = true;
    aberta = false;
    bolinha.setAttribute('aria-expanded', 'false');
    bolinha.setAttribute('aria-label', 'Abrir o Sidinho');
    paraAJanela({ tipo: 'sinc:visivel', visivel: false });
  }

  bolinha.addEventListener('click', function () {
    if (aberta) fechar();
    else abrir();
  });

  // RN-BO-07: o X esconde a bolinha e a janela até a página ser recarregada.
  esconder.addEventListener('click', function () {
    fechar();
    sidinho.classList.add('escondido');
  });

  document.getElementById('aplicar').addEventListener('click', function () {
    fechar();
    if (iframe) iframe.parentNode.removeChild(iframe);
    iframe = null;
    sidinho.classList.remove('escondido');
  });
})();
