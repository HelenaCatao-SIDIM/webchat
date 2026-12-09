/*
 * Texto simples da conversa (RN-CV-06): separa o texto em pedaços e marca só os links https.
 * Nunca gera HTML: a janela transforma cada pedaço em nó de texto ou link.
 * ES2017, sem lookbehind (Safari anterior à 16.4).
 */
(function (raiz) {
  'use strict';

  var LINK = /https:\/\/[^\s<>"'`]+/gi;
  var PONTUACAO_FINAL = /[.,;:!?)\]}]+$/;

  function linkValido(endereco) {
    try {
      var url = new URL(endereco);
      return url.protocol === 'https:' && url.hostname.length > 0 && !url.username && !url.password;
    } catch (e) {
      return false;
    }
  }

  /** Devolve [{ texto }, { texto, link }]. Endereço que não é https válido fica como texto. */
  function partes(texto) {
    var resultado = [];
    var ultimo = 0;
    var achado;
    texto = typeof texto === 'string' ? texto : '';
    LINK.lastIndex = 0;

    while ((achado = LINK.exec(texto)) !== null) {
      var endereco = achado[0];
      var sobra = '';
      var final = PONTUACAO_FINAL.exec(endereco);
      if (final) {
        sobra = final[0];
        endereco = endereco.slice(0, endereco.length - sobra.length);
      }

      if (achado.index > ultimo) resultado.push({ texto: texto.slice(ultimo, achado.index) });
      if (endereco.length > 0 && linkValido(endereco)) resultado.push({ texto: endereco, link: endereco });
      else if (endereco.length > 0) resultado.push({ texto: endereco });
      if (sobra) resultado.push({ texto: sobra });
      ultimo = achado.index + achado[0].length;
    }

    if (ultimo < texto.length) resultado.push({ texto: texto.slice(ultimo) });
    return resultado;
  }

  var api = { partes: partes, linkValido: linkValido };
  raiz.WebchatTexto = api;
  if (typeof module !== 'undefined' && module.exports) module.exports = api;
})(typeof window !== 'undefined' ? window : this);
