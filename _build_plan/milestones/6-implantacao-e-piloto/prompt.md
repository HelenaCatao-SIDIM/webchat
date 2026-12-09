# Milestone M6 — Implantação e piloto

Você vai entrar em plan mode para planejar e depois construir o milestone M6 do webchat (Sidinho).

Repositórios deste milestone: webchat, sinc e serpia.

## Contexto

- Plano e escopo deste milestone: `@docs/produto/8-milestones-do-mvp.md` (seção M6).
- Regras: `@docs/produto/2-especificacao-funcional.md`, seções nenhuma regra nova; confira o capítulo 4 e o 7 em produção. No piloto vale o limite de `@docs/produto/7-escopo-do-mvp.md`; o que a Especificação descreve além disso NÃO entra.
- Decisões técnicas: `@docs/produto/3-arquitetura.md` e ADR-010 em `@docs/produto/4-adrs.md`.
- O que já foi construído: `@_build_plan/milestones/*/milestone-log.md` dos milestones anteriores.
- Regras de construção: `@AGENTS.md`.
- Os modelos de serviço, nginx e deploy ficam em `deploy/` deste repositório, como no ReportS (SINC ADR-036). Nada de segredo no repositório. Os pré-requisitos fora do código estão no M6.

## Bloqueios

QA-001 (onde roda o SERPIA). Se não estiver decidida: prepare a implantação do webchat e deixe o endereço do SERPIA em configuração, sinalizando no milestone-log.

## Sua tarefa

1. Planeje só o milestone M6. Nada de milestones seguintes, nada classificado como PÓS.
2. Depois que eu confirmar o plano, construa.
3. Verifique contra o "Pronto quando" do M6.
4. Atualize `docs/produto/` no mesmo commit (Changelog em Não lançado; Especificação com linha no Controle de versão se o comportamento mudar; rota ou migração exige a Arquitetura).
5. Escreva `_build_plan/milestones/6-implantacao-e-piloto/milestone-log.md`:
   - `## O que há de novo no sistema` no topo: lista curta, em linguagem de quem usa.
   - Depois: o que foi construído (arquivos, modelos, rotas), decisões tomadas que a documentação não previa, o que o próximo milestone precisa saber, diferenças em relação à documentação e por quê.
6. Se você tomou uma decisão técnica relevante ou encontrou uma lacuna na Especificação, liste em `## Para a documentação` no milestone-log: a skill `sidim-product-docs` registra como ADR, QA ou lacuna na próxima revisão.

Use AskUserQuestion para tirar dúvidas e fechar o plano.
