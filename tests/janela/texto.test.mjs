// Testes do texto da janela (RN-CV-06). Rodar com: node --test tests/janela/*.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const { partes, linkValido } = require('../../src/Webchat.Api/wwwroot/janela/texto.js');

test('texto sem link fica inteiro', () => {
  assert.deepEqual(partes('Abra o menu.\nDepois clique.'), [{ texto: 'Abra o menu.\nDepois clique.' }]);
});

test('link https vira link e a pontuação do fim fica de fora', () => {
  assert.deepEqual(partes('Veja https://ajuda.sidim.com.br/serp/notas.'), [
    { texto: 'Veja ' },
    { texto: 'https://ajuda.sidim.com.br/serp/notas', link: 'https://ajuda.sidim.com.br/serp/notas' },
    { texto: '.' },
  ]);
});

test('http, javascript e data ficam como texto', () => {
  for (const texto of ['http://exemplo.com', 'javascript:alert(1)', 'data:text/html,<b>x</b>']) {
    assert.ok(partes(texto).every((p) => !p.link), texto);
  }
});

test('html vindo da IA é só texto', () => {
  assert.deepEqual(partes('<img src=x onerror=alert(1)>'), [{ texto: '<img src=x onerror=alert(1)>' }]);
});

test('link com usuário e senha não vira link', () => {
  assert.equal(linkValido('https://user:senha@exemplo.com'), false);
  assert.ok(partes('https://user:senha@exemplo.com').every((p) => !p.link));
});

test('vários links no mesmo texto', () => {
  const links = partes('a https://um.com b https://dois.com/x?y=1 c').filter((p) => p.link).map((p) => p.link);
  assert.deepEqual(links, ['https://um.com', 'https://dois.com/x?y=1']);
});

test('aspas e sinais de menor encerram o link', () => {
  const r = partes('"https://um.com" <https://dois.com>');
  assert.deepEqual(r.filter((p) => p.link).map((p) => p.link), ['https://um.com', 'https://dois.com']);
});
