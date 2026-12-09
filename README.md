# Webchat (Sidinho)

Serviço de chat da SIDIM dentro dos ERPs. Quem usa o ERP conversa com o **Sidinho**, que responde dúvidas sobre o sistema com a IA daquele ERP. A bolinha chega ao ERP pelo `sinc.js` do SINC e é liberada no SINC Admin, sem mudança no ERP.

- Documentação do produto: [`docs/produto/`](docs/produto/1-product-overview.md)
- Plano de entrega: [`docs/produto/8-milestones-do-mvp.md`](docs/produto/8-milestones-do-mvp.md)
- Regras para quem constrói: [`AGENTS.md`](AGENTS.md)

Stack: .NET 8, ASP.NET Core, PostgreSQL (EF Core), no servidor do SINC. Situação: M1 entregue (a janela conversando com uma IA simulada, só em desenvolvimento); M2 entregue (as perguntas do SERP respondidas pelo SERPIA, sem WhatsApp, ainda só em desenvolvimento); M3 entregue (a bolinha no ERP de demonstração do SINC, liberada no SINC Admin, abrindo a janela do webchat, ainda só em desenvolvimento); próximo: M4.
