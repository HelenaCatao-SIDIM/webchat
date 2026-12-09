# Milestone M1 — Base do webchat

Você vai entrar em plan mode para planejar e depois construir o milestone M1 do webchat (Sidinho).

Repositórios deste milestone: webchat.

## Contexto

- Plano e escopo deste milestone: `@docs/produto/8-milestones-do-mvp.md` (seção M1).
- Regras: `@docs/produto/2-especificacao-funcional.md`, seções 5.1 a 5.4 e 5.6 (RN-CV-01 a RN-CV-11, RN-CV-13), 4.1 (RN-BO-02), 6 (RN-IA-01 a RN-IA-05) e 3 (modelo de dados). No piloto vale o limite de `@docs/produto/7-escopo-do-mvp.md`; o que a Especificação descreve além disso NÃO entra.
- Decisões técnicas: `@docs/produto/3-arquitetura.md` e ADR-002, ADR-004, ADR-005, ADR-006, ADR-007 e ADR-009 em `@docs/produto/4-adrs.md`.
- O que já foi construído: `@_build_plan/milestones/*/milestone-log.md` dos milestones anteriores.
- Regras de construção: `@AGENTS.md`.
- Este é o primeiro milestone: o repositório só tem a documentação. Crie a solução .NET 8 seguindo a Arquitetura (módulos, rotas planejadas, Frontend).

## Bloqueios

Nenhum.

## Sua tarefa

1. Planeje só o milestone M1. Nada de milestones seguintes, nada classificado como PÓS.
2. Depois que eu confirmar o plano, construa.
3. Verifique contra o "Pronto quando" do M1.
4. Atualize `docs/produto/` no mesmo commit (Changelog em Não lançado; Especificação com linha no Controle de versão se o comportamento mudar; rota ou migração exige a Arquitetura).
5. Escreva `_build_plan/milestones/1-base-do-webchat/milestone-log.md`:
   - `## O que há de novo no sistema` no topo: lista curta, em linguagem de quem usa.
   - Depois: o que foi construído (arquivos, modelos, rotas), decisões tomadas que a documentação não previa, o que o próximo milestone precisa saber, diferenças em relação à documentação e por quê.
6. Se você tomou uma decisão técnica relevante ou encontrou uma lacuna na Especificação, liste em `## Para a documentação` no milestone-log: a skill `sidim-product-docs` registra como ADR, QA ou lacuna na próxima revisão.

Use AskUserQuestion para tirar dúvidas e fechar o plano.
