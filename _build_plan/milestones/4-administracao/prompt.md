# Milestone M4 — Administração

Você vai entrar em plan mode para planejar e depois construir o milestone M4 do webchat (Sidinho).

Repositórios deste milestone: sinc e webchat.

## Contexto

- Plano e escopo deste milestone: `@docs/produto/8-milestones-do-mvp.md` (seção M4).
- Regras: `@docs/produto/2-especificacao-funcional.md`, seções 7 (RN-AD-01 a RN-AD-07, com a busca pelo protocolo: é com ele que o suporte chega à conversa a partir do resumo enviado pelo WhatsApp, ADR-011) e 3 (lido da plataforma). No piloto vale o limite de `@docs/produto/7-escopo-do-mvp.md`; o que a Especificação descreve além disso NÃO entra.
- Decisões técnicas: `@docs/produto/3-arquitetura.md` e ADR-003 em `@docs/produto/4-adrs.md`.
- O que já foi construído: `@_build_plan/milestones/*/milestone-log.md` dos milestones anteriores.
- Regras de construção: `@AGENTS.md`.
- No `sinc`: migração aditiva da plataforma aceitando o produto `webchat` em `permissions` e a classe `PermissoesDoWebchatNaPlataforma`, no modelo de `PermissoesDoReportsNaPlataforma` (SINC ADR-035), com a tarefa no `bin/deploy`. No `webchat`: o contexto da plataforma não tem migrações e nunca cria nem altera tabelas dela.

## Bloqueios

Nenhum.

## Sua tarefa

1. Planeje só o milestone M4. Nada de milestones seguintes, nada classificado como PÓS.
2. Depois que eu confirmar o plano, construa.
3. Verifique contra o "Pronto quando" do M4.
4. Atualize `docs/produto/` no mesmo commit (Changelog em Não lançado; Especificação com linha no Controle de versão se o comportamento mudar; rota ou migração exige a Arquitetura).
5. Escreva `_build_plan/milestones/4-administracao/milestone-log.md`:
   - `## O que há de novo no sistema` no topo: lista curta, em linguagem de quem usa.
   - Depois: o que foi construído (arquivos, modelos, rotas), decisões tomadas que a documentação não previa, o que o próximo milestone precisa saber, diferenças em relação à documentação e por quê.
6. Se você tomou uma decisão técnica relevante ou encontrou uma lacuna na Especificação, liste em `## Para a documentação` no milestone-log: a skill `sidim-product-docs` registra como ADR, QA ou lacuna na próxima revisão.

Use AskUserQuestion para tirar dúvidas e fechar o plano.
