-- O que o usuário de banco do webchat pode fazer na plataforma: cópia, para os testes, do que o SINC aplica
-- a cada publicação (`PermissoesDoWebchatNaPlataforma`, em app/services/permissoes_do_webchat_na_plataforma.rb
-- no SINC; ADR-041 do SINC, ADR-003 do webchat). Os testes do webchat conectam na plataforma com um papel que tem
-- só isto, para provar que o webchat não precisa de mais. Mudou a lista no SINC: mude aqui.
-- {papel} é trocado pelo nome do papel de teste.

REVOKE ALL ON ALL TABLES IN SCHEMA public FROM {papel};
REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM {papel};
GRANT USAGE ON SCHEMA public TO {papel};
GRANT SELECT ON erp_systems, users, roles, role_permissions, user_roles, permissions, customers, clients, client_users TO {papel};
GRANT INSERT (codigo, produto, grupo, descricao, ativa) ON permissions TO {papel};
GRANT UPDATE (grupo, descricao, ativa, updated_at) ON permissions TO {papel};
GRANT USAGE ON SEQUENCE permissions_id_seq TO {papel};
