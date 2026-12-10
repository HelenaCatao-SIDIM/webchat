-- Estrutura do banco `plataforma` do SINC, só para os testes do webchat (nunca roda fora deles).
-- O webchat não cria nem altera tabelas da plataforma (ADR-003): este arquivo é uma cópia do que as
-- migrações do SINC criam, para os testes rodarem num banco próprio e descartável.
-- Gerado com: pg_dump --schema-only --no-owner --no-privileges --no-comments
--   -T schema_migrations -T ar_internal_metadata plataforma_development
-- a partir do SINC na migração 20261210120000 (AcceptWebchatPermissions). Mudou a plataforma no SINC
-- naquilo que o webchat lê: gere de novo.

CREATE TABLE public.client_users (
    id bigint NOT NULL,
    cargo character varying,
    cbo_codigo character varying,
    cbo_titulo character varying,
    client_id bigint NOT NULL,
    cpf character varying,
    created_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    criado_por_user_id bigint,
    estado character varying DEFAULT 'confirmado'::character varying NOT NULL,
    external_user_id character varying,
    nome character varying,
    origem character varying DEFAULT 'painel_sinc'::character varying NOT NULL,
    setor character varying,
    telefone character varying,
    updated_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT client_users_cbo_formato CHECK (((cbo_codigo)::text ~ '^[0-9]{6}$'::text)),
    CONSTRAINT client_users_cpf_formato CHECK (((cpf)::text ~ '^[0-9]{11}$'::text)),
    CONSTRAINT client_users_estado CHECK (((estado)::text = ANY (ARRAY[('confirmado'::character varying)::text, ('provisorio'::character varying)::text, ('unido'::character varying)::text]))),
    CONSTRAINT client_users_id_do_erp_so_no_confirmado CHECK ((((estado)::text = 'confirmado'::text) = (external_user_id IS NOT NULL))),
    CONSTRAINT client_users_nome_sem_id_do_erp CHECK ((((estado)::text = 'confirmado'::text) OR (COALESCE(btrim((nome)::text), ''::text) <> ''::text))),
    CONSTRAINT client_users_origem CHECK (((origem)::text = ANY (ARRAY[('painel_sinc'::character varying)::text, ('campo_reports'::character varying)::text, ('cadastro_reports'::character varying)::text, ('importacao_erp'::character varying)::text])))
);

CREATE SEQUENCE public.client_users_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;

ALTER SEQUENCE public.client_users_id_seq OWNED BY public.client_users.id;

CREATE TABLE public.clients (
    id bigint NOT NULL,
    created_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    customer_id bigint,
    estado character varying DEFAULT 'sem_cliente'::character varying NOT NULL,
    ligacao_forma character varying,
    ligado_em timestamp(6) without time zone,
    ligado_por_user_id bigint,
    nome_antigo character varying,
    sistema character varying NOT NULL,
    tenant_id character varying,
    tenant_id_unido character varying,
    unido_a_id bigint,
    updated_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT clients_estado CHECK (((estado)::text = ANY (ARRAY[('em_implantacao'::character varying)::text, ('sem_cliente'::character varying)::text, ('vinculado'::character varying)::text, ('unido'::character varying)::text]))),
    CONSTRAINT clients_ligacao_forma CHECK (((ligacao_forma)::text = ANY (ARRAY[('migracao'::character varying)::text, ('automatica'::character varying)::text, ('revisao'::character varying)::text]))),
    CONSTRAINT clients_tenant_ou_customer CHECK (((tenant_id IS NOT NULL) OR (customer_id IS NOT NULL) OR ((estado)::text = 'unido'::text)))
);

CREATE SEQUENCE public.clients_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;

ALTER SEQUENCE public.clients_id_seq OWNED BY public.clients.id;

CREATE TABLE public.customers (
    id bigint NOT NULL,
    ativo boolean DEFAULT true NOT NULL,
    clickup_cliente_option_id character varying,
    clickup_match_sugerido_nome character varying,
    clickup_match_sugerido_option_id character varying,
    clickup_sync_status character varying DEFAULT 'pendente'::character varying NOT NULL,
    clickup_synced_at timestamp(6) without time zone,
    cnpj character varying,
    created_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    criado_por_user_id bigint,
    fortics_nomes jsonb DEFAULT '[]'::jsonb NOT NULL,
    nome character varying NOT NULL,
    origem character varying DEFAULT 'sinc'::character varying NOT NULL,
    updated_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT customers_clickup_sync_status CHECK (((clickup_sync_status)::text = ANY (ARRAY[('pendente'::character varying)::text, ('confirmado'::character varying)::text, ('match_incerto'::character varying)::text, ('sem_match'::character varying)::text]))),
    CONSTRAINT customers_cnpj_formato CHECK (((cnpj)::text ~ '^[0-9]{14}$'::text)),
    CONSTRAINT customers_origem CHECK (((origem)::text = ANY (ARRAY[('sinc'::character varying)::text, ('manual'::character varying)::text])))
);

CREATE SEQUENCE public.customers_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;

ALTER SEQUENCE public.customers_id_seq OWNED BY public.customers.id;

CREATE TABLE public.erp_systems (
    id bigint NOT NULL,
    ativo boolean DEFAULT true NOT NULL,
    clickup_opcao_nome character varying,
    codigo character varying NOT NULL,
    created_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    fortics_nome character varying,
    nome character varying NOT NULL,
    posicao integer DEFAULT 0 NOT NULL,
    updated_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT erp_systems_codigo_formato CHECK ((((codigo)::text ~ '^[a-z0-9_]+$'::text) AND ((codigo)::text <> 'todos'::text)))
);

CREATE SEQUENCE public.erp_systems_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;

ALTER SEQUENCE public.erp_systems_id_seq OWNED BY public.erp_systems.id;

CREATE TABLE public.permissions (
    id bigint NOT NULL,
    ativa boolean DEFAULT true NOT NULL,
    codigo character varying NOT NULL,
    created_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    descricao character varying NOT NULL,
    grupo character varying NOT NULL,
    produto character varying NOT NULL,
    updated_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT permissions_codigo_formato CHECK ((((codigo)::text ~ '^[a-z]+(\.[a-z_]+)+$'::text) AND (split_part((codigo)::text, '.'::text, 1) = (produto)::text))),
    CONSTRAINT permissions_produto CHECK (((produto)::text = ANY ((ARRAY['plataforma'::character varying, 'sinc'::character varying, 'reports'::character varying, 'webchat'::character varying])::text[])))
);

CREATE SEQUENCE public.permissions_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;

ALTER SEQUENCE public.permissions_id_seq OWNED BY public.permissions.id;

CREATE TABLE public.role_permissions (
    id bigint NOT NULL,
    created_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    permission_id bigint NOT NULL,
    role_id bigint NOT NULL,
    updated_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);

CREATE SEQUENCE public.role_permissions_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;

ALTER SEQUENCE public.role_permissions_id_seq OWNED BY public.role_permissions.id;

CREATE TABLE public.roles (
    id bigint NOT NULL,
    created_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    descricao character varying,
    nome character varying NOT NULL,
    protegido boolean DEFAULT false NOT NULL,
    updated_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);

CREATE SEQUENCE public.roles_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;

ALTER SEQUENCE public.roles_id_seq OWNED BY public.roles.id;

CREATE TABLE public.sessions (
    id bigint NOT NULL,
    created_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    ip_address character varying,
    updated_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    user_agent character varying,
    user_id bigint NOT NULL
);

CREATE SEQUENCE public.sessions_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;

ALTER SEQUENCE public.sessions_id_seq OWNED BY public.sessions.id;

CREATE TABLE public.user_roles (
    id bigint NOT NULL,
    created_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    escopo_customer_id bigint,
    escopo_sistema character varying,
    role_id bigint NOT NULL,
    updated_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    user_id bigint NOT NULL
);

CREATE SEQUENCE public.user_roles_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;

ALTER SEQUENCE public.user_roles_id_seq OWNED BY public.user_roles.id;

CREATE TABLE public.users (
    id bigint NOT NULL,
    active boolean DEFAULT true NOT NULL,
    created_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    email_address character varying NOT NULL,
    nome character varying,
    password_digest character varying NOT NULL,
    telefone character varying,
    updated_at timestamp(6) without time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT users_email_minusculo CHECK (((email_address)::text = lower((email_address)::text))),
    CONSTRAINT users_telefone_formato CHECK (((telefone)::text ~ '^[0-9]{10,11}$'::text))
);

CREATE SEQUENCE public.users_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;

ALTER SEQUENCE public.users_id_seq OWNED BY public.users.id;

ALTER TABLE ONLY public.client_users ALTER COLUMN id SET DEFAULT nextval('public.client_users_id_seq'::regclass);

ALTER TABLE ONLY public.clients ALTER COLUMN id SET DEFAULT nextval('public.clients_id_seq'::regclass);

ALTER TABLE ONLY public.customers ALTER COLUMN id SET DEFAULT nextval('public.customers_id_seq'::regclass);

ALTER TABLE ONLY public.erp_systems ALTER COLUMN id SET DEFAULT nextval('public.erp_systems_id_seq'::regclass);

ALTER TABLE ONLY public.permissions ALTER COLUMN id SET DEFAULT nextval('public.permissions_id_seq'::regclass);

ALTER TABLE ONLY public.role_permissions ALTER COLUMN id SET DEFAULT nextval('public.role_permissions_id_seq'::regclass);

ALTER TABLE ONLY public.roles ALTER COLUMN id SET DEFAULT nextval('public.roles_id_seq'::regclass);

ALTER TABLE ONLY public.sessions ALTER COLUMN id SET DEFAULT nextval('public.sessions_id_seq'::regclass);

ALTER TABLE ONLY public.user_roles ALTER COLUMN id SET DEFAULT nextval('public.user_roles_id_seq'::regclass);

ALTER TABLE ONLY public.users ALTER COLUMN id SET DEFAULT nextval('public.users_id_seq'::regclass);

ALTER TABLE ONLY public.client_users
    ADD CONSTRAINT client_users_pkey PRIMARY KEY (id);

ALTER TABLE ONLY public.clients
    ADD CONSTRAINT clients_pkey PRIMARY KEY (id);

ALTER TABLE ONLY public.customers
    ADD CONSTRAINT customers_pkey PRIMARY KEY (id);

ALTER TABLE ONLY public.erp_systems
    ADD CONSTRAINT erp_systems_pkey PRIMARY KEY (id);

ALTER TABLE ONLY public.permissions
    ADD CONSTRAINT permissions_pkey PRIMARY KEY (id);

ALTER TABLE ONLY public.role_permissions
    ADD CONSTRAINT role_permissions_pkey PRIMARY KEY (id);

ALTER TABLE ONLY public.roles
    ADD CONSTRAINT roles_pkey PRIMARY KEY (id);

ALTER TABLE ONLY public.sessions
    ADD CONSTRAINT sessions_pkey PRIMARY KEY (id);

ALTER TABLE ONLY public.user_roles
    ADD CONSTRAINT user_roles_pkey PRIMARY KEY (id);

ALTER TABLE ONLY public.users
    ADD CONSTRAINT users_pkey PRIMARY KEY (id);

CREATE UNIQUE INDEX index_client_users_cpf_por_sistema_do_cliente ON public.client_users USING btree (client_id, cpf) WHERE ((cpf IS NOT NULL) AND ((estado)::text <> 'unido'::text));

CREATE INDEX index_client_users_on_client_id ON public.client_users USING btree (client_id);

CREATE UNIQUE INDEX index_client_users_on_client_id_and_external_user_id ON public.client_users USING btree (client_id, external_user_id);

CREATE INDEX index_client_users_on_cpf ON public.client_users USING btree (cpf);

CREATE INDEX index_clients_on_customer_id ON public.clients USING btree (customer_id);

CREATE INDEX index_clients_on_estado ON public.clients USING btree (estado);

CREATE UNIQUE INDEX index_clients_on_sistema_and_tenant_id ON public.clients USING btree (sistema, tenant_id) WHERE (tenant_id IS NOT NULL);

CREATE INDEX index_clients_on_unido_a_id ON public.clients USING btree (unido_a_id);

CREATE UNIQUE INDEX index_customers_on_clickup_cliente_option_id ON public.customers USING btree (clickup_cliente_option_id) WHERE (clickup_cliente_option_id IS NOT NULL);

CREATE UNIQUE INDEX index_customers_on_cnpj ON public.customers USING btree (cnpj) WHERE (cnpj IS NOT NULL);

CREATE UNIQUE INDEX index_erp_systems_on_codigo ON public.erp_systems USING btree (codigo);

CREATE UNIQUE INDEX index_permissions_on_codigo ON public.permissions USING btree (codigo);

CREATE INDEX index_role_permissions_on_permission_id ON public.role_permissions USING btree (permission_id);

CREATE INDEX index_role_permissions_on_role_id ON public.role_permissions USING btree (role_id);

CREATE UNIQUE INDEX index_role_permissions_on_role_id_and_permission_id ON public.role_permissions USING btree (role_id, permission_id);

CREATE UNIQUE INDEX index_roles_on_lower_nome ON public.roles USING btree (lower((nome)::text));

CREATE UNIQUE INDEX index_roles_um_protegido ON public.roles USING btree (protegido) WHERE protegido;

CREATE INDEX index_sessions_on_user_id ON public.sessions USING btree (user_id);

CREATE INDEX index_user_roles_on_escopo_customer_id ON public.user_roles USING btree (escopo_customer_id);

CREATE INDEX index_user_roles_on_role_id ON public.user_roles USING btree (role_id);

CREATE INDEX index_user_roles_on_user_id ON public.user_roles USING btree (user_id);

CREATE UNIQUE INDEX index_user_roles_unico ON public.user_roles USING btree (user_id, role_id, COALESCE(escopo_sistema, ''::character varying), COALESCE(escopo_customer_id, (0)::bigint));

CREATE UNIQUE INDEX index_users_on_email_address ON public.users USING btree (email_address);

ALTER TABLE ONLY public.user_roles
    ADD CONSTRAINT fk_rails_318345354e FOREIGN KEY (user_id) REFERENCES public.users(id);

ALTER TABLE ONLY public.user_roles
    ADD CONSTRAINT fk_rails_3369e0d5fc FOREIGN KEY (role_id) REFERENCES public.roles(id);

ALTER TABLE ONLY public.role_permissions
    ADD CONSTRAINT fk_rails_439e640a3f FOREIGN KEY (permission_id) REFERENCES public.permissions(id);

ALTER TABLE ONLY public.role_permissions
    ADD CONSTRAINT fk_rails_60126080bd FOREIGN KEY (role_id) REFERENCES public.roles(id) ON DELETE CASCADE;

ALTER TABLE ONLY public.sessions
    ADD CONSTRAINT fk_rails_758836b4f0 FOREIGN KEY (user_id) REFERENCES public.users(id);

ALTER TABLE ONLY public.client_users
    ADD CONSTRAINT fk_rails_91818ac2d3 FOREIGN KEY (client_id) REFERENCES public.clients(id);

ALTER TABLE ONLY public.user_roles
    ADD CONSTRAINT fk_rails_96da9aa796 FOREIGN KEY (escopo_customer_id) REFERENCES public.customers(id);

ALTER TABLE ONLY public.clients
    ADD CONSTRAINT fk_rails_acf7e073e4 FOREIGN KEY (customer_id) REFERENCES public.customers(id);

ALTER TABLE ONLY public.clients
    ADD CONSTRAINT fk_rails_cd382d746f FOREIGN KEY (unido_a_id) REFERENCES public.clients(id);
