# Milestone M5 — Abre no erro

Você vai entrar em plan mode para planejar e depois construir o milestone M5 do webchat (Sidinho).

Repositórios deste milestone: sinc e webchat.

## Contexto

- Plano e escopo deste milestone: `@docs/produto/8-milestones-do-mvp.md` (seção M5).
- Regras: `@docs/produto/2-especificacao-funcional.md`, seções 4.3 (RN-BO-09 a RN-BO-11), 5.5 (RN-CV-12) e 6 (RN-IA-02, contexto). No piloto vale o limite de `@docs/produto/7-escopo-do-mvp.md`; o que a Especificação descreve além disso NÃO entra.
- Decisões técnicas: `@docs/produto/3-arquitetura.md` e ADR-008 em `@docs/produto/4-adrs.md`.
- O que já foi construído: `@_build_plan/milestones/*/milestone-log.md` dos milestones anteriores.
- Regras de construção: `@AGENTS.md`.
- A observação da página é uma exceção à regra do SINC de não tocar a página do ERP: registre o ADR correspondente na documentação do SINC.

## Bloqueios

QA-002 (como o SERP mostra os erros na tela). Se não estiver decidida: não invente as regras do SERP; construa a observação e o balão com as regras do SERP isoladas num lugar só, teste com um erro de exemplo na página de demonstração e sinalize no milestone-log.

## Sua tarefa

1. Planeje só o milestone M5. Nada de milestones seguintes, nada classificado como PÓS.
2. Depois que eu confirmar o plano, construa.
3. Verifique contra o "Pronto quando" do M5.
4. Atualize `docs/produto/` no mesmo commit (Changelog em Não lançado; Especificação com linha no Controle de versão se o comportamento mudar; rota ou migração exige a Arquitetura).
5. Escreva `_build_plan/milestones/5-abre-no-erro/milestone-log.md`:
   - `## O que há de novo no sistema` no topo: lista curta, em linguagem de quem usa.
   - Depois: o que foi construído (arquivos, modelos, rotas), decisões tomadas que a documentação não previa, o que o próximo milestone precisa saber, diferenças em relação à documentação e por quê.
6. Se você tomou uma decisão técnica relevante ou encontrou uma lacuna na Especificação, liste em `## Para a documentação` no milestone-log: a skill `sidim-product-docs` registra como ADR, QA ou lacuna na próxima revisão.

Use AskUserQuestion para tirar dúvidas e fechar o plano.
