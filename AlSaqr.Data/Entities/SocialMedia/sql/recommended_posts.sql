-- For You feeds. Written by the batch job (`python -m alsaqr_algo rank --write`), read by GET /api/ForYou.
-- (user_id, rank) is unique, so ordering a page by rank is deterministic.
create table if not exists "alsaqr-2026".recommended_posts (
  user_id uuid not null references "alsaqr-2026".users (id) on delete cascade,
  post_id uuid not null references "alsaqr-2026".posts (id) on delete cascade,
  rank integer not null,
  score double precision not null,
  source character varying not null,
  social_proof_user_ids uuid[] not null default '{}',
  generated_at timestamp with time zone not null default now(),
  primary key (user_id, post_id),
  constraint recommended_posts_rank unique (user_id, rank)
);
create index if not exists recommended_posts_post on "alsaqr-2026".recommended_posts (post_id);

create or replace function "alsaqr-2026".get_recommended_posts_count(p_user_id uuid)
returns bigint language sql stable set search_path = '' as $$
  select count(*) from "alsaqr-2026".recommended_posts where user_id = p_user_id;
$$;

-- Feeds reveal taste, so the public anon key must not read them; the API uses the service role.
alter table "alsaqr-2026".recommended_posts enable row level security;
revoke execute on function "alsaqr-2026".get_recommended_posts_count(uuid) from public;
do $$ begin
  if exists (select from pg_roles where rolname = 'service_role') then
    revoke all on "alsaqr-2026".recommended_posts from anon, authenticated;
    revoke execute on function "alsaqr-2026".get_recommended_posts_count(uuid) from anon, authenticated;
    grant usage on schema "alsaqr-2026" to service_role;
    grant select, insert, delete on "alsaqr-2026".recommended_posts to service_role;
    grant execute on function "alsaqr-2026".get_recommended_posts_count(uuid) to service_role;
  end if;
end $$;
