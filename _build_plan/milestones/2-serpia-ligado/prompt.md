# Milestone M2 — SERPIA ligado

Você vai entrar em plan mode para planejar e depois construir o milestone M2 do webchat (Sidinho).

Repositórios deste milestone: serpia e webchat.

## Contexto

- Plano e escopo deste milestone: `@docs/produto/8-milestones-do-mvp.md` (seção M2).
- Regras: `@docs/produto/2-especificacao-funcional.md`, seções 6 (RN-IA-01 a RN-IA-05) e 5.3 (RN-CV-08, RN-CV-09). No piloto vale o limite de `@docs/produto/7-escopo-do-mvp.md`; o que a Especificação descreve além disso NÃO entra.
- Decisões técnicas: `@docs/produto/3-arquitetura.md` e ADR-007 (mudanças no SERPIA, itens 1 a 6) em `@docs/produto/4-adrs.md`.
- O que já foi construído: `@_build_plan/milestones/*/milestone-log.md` dos milestones anteriores.
- Regras de construção: `@AGENTS.md`.
- As mudanças do SERPIA são no repositório `serpia` (leia o `AGENTS.md` dele antes). Comece pelo item 1 do ADR-007: a pasta `src/AgenteSuporte.Api/Projeto/` não está versionada, e o `.gitignore` precisa trocar `projeto/` por `/projeto/`. Se a pasta não existir na sua cópia, peça à Helena os arquivos `ProjetoService`, `BuscaTextoService` e `GitService` antes de seguir.

## Bloqueios

Nenhum. Para rodar o SERPIA localmente você precisa de uma cópia do código do SERP e da chave do modelo: se não estiverem disponíveis, teste o webchat contra um SERPIA simulado no mesmo contrato e sinalize no milestone-log.

## Sua tarefa

1. Planeje só o milestone M2. Nada de milestones seguintes, nada classificado como PÓS.
2. Depois que eu confirmar o plano, construa.
3. Verifique contra o "Pronto quando" do M2.
4. Atualize `docs/produto/` no mesmo commit (Changelog em Não lançado; Especificação com linha no Controle de versão se o comportamento mudar; rota ou migração exige a Arquitetura).
5. Escreva `_build_plan/milestones/2-serpia-ligado/milestone-log.md`:
   - `## O que há de novo no sistema` no topo: lista curta, em linguagem de quem usa.
   - Depois: o que foi construído (arquivos, modelos, rotas), decisões tomadas que a documentação não previa, o que o próximo milestone precisa saber, diferenças em relação à documentação e por quê.
6. Se você tomou uma decisão técnica relevante ou encontrou uma lacuna na Especificação, liste em `## Para a documentação` no milestone-log: a skill `sidim-product-docs` registra como ADR, QA ou lacuna na próxima revisão.

Use AskUserQuestion para tirar dúvidas e fechar o plano.
