# Milestone M3 — Bolinha no SINC

Você vai entrar em plan mode para planejar e depois construir o milestone M3 do webchat (Sidinho).

Repositórios deste milestone: sinc e webchat.

## Contexto

- Plano e escopo deste milestone: `@docs/produto/8-milestones-do-mvp.md` (seção M3).
- Regras: `@docs/produto/2-especificacao-funcional.md`, seções 4.1 e 4.2 (RN-BO-01, RN-BO-03 a RN-BO-08) e 5.1 (RN-CV-01). No piloto vale o limite de `@docs/produto/7-escopo-do-mvp.md`; o que a Especificação descreve além disso NÃO entra.
- Decisões técnicas: `@docs/produto/3-arquitetura.md` e ADR-004 e ADR-005 em `@docs/produto/4-adrs.md`.
- O que já foi construído: `@_build_plan/milestones/*/milestone-log.md` dos milestones anteriores.
- Regras de construção: `@AGENTS.md`.
- A maior parte é no repositório `sinc`: siga o `AGENTS.md` dele e atualize a documentação dele (`docs/produto/`) no mesmo commit, como ele exige. Use o ERP de demonstração do SINC (`/demo/host`) para testar. A bolinha mora no `sinc.js` (Shadow DOM, sem dependências novas); meça o tamanho do `sinc.js` antes e depois com `npm run build:panel`.
- O quadro da janela precisa de `allow="clipboard-write"`, como em `src/Webchat.Api/HostDeTeste/host.js`: sem ele, o "Copiar resumo" do encaminhamento cai na cópia manual (ADR-011).

## Bloqueios

Nenhum.

## Sua tarefa

1. Planeje só o milestone M3. Nada de milestones seguintes, nada classificado como PÓS.
2. Depois que eu confirmar o plano, construa.
3. Verifique contra o "Pronto quando" do M3.
4. Atualize `docs/produto/` no mesmo commit (Changelog em Não lançado; Especificação com linha no Controle de versão se o comportamento mudar; rota ou migração exige a Arquitetura).
5. Escreva `_build_plan/milestones/3-bolinha-no-sinc/milestone-log.md`:
   - `## O que há de novo no sistema` no topo: lista curta, em linguagem de quem usa.
   - Depois: o que foi construído (arquivos, modelos, rotas), decisões tomadas que a documentação não previa, o que o próximo milestone precisa saber, diferenças em relação à documentação e por quê.
6. Se você tomou uma decisão técnica relevante ou encontrou uma lacuna na Especificação, liste em `## Para a documentação` no milestone-log: a skill `sidim-product-docs` registra como ADR, QA ou lacuna na próxima revisão.

Use AskUserQuestion para tirar dúvidas e fechar o plano.
