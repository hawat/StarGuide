create extension if not exists vector;
create extension if not exists pg_trgm;
create table if not exists device(
 id uuid primary key default gen_random_uuid(), name text not null, client text not null,
 project text not null, bot text not null, token text unique, pairing text unique,
 expires timestamptz, seen timestamptz, revoked boolean default false);
create table if not exists entry(
 id uuid primary key default gen_random_uuid(), project text not null, kind text not null,
 name text not null, version text not null, body jsonb not null, author text not null,
 published boolean not null, created timestamptz default now(),
 unique(project,kind,name,version));
create table if not exists chunk(
 id bigint generated always as identity primary key, source uuid references entry on delete cascade,
 content text not null, embedding vector(1024), ts tsvector generated always as (to_tsvector('simple',content)) stored);
create index if not exists chunk_text on chunk using gin(ts);
create index if not exists chunk_tri on chunk using gin(content gin_trgm_ops);
create index if not exists chunk_vector on chunk using hnsw(embedding vector_cosine_ops);
create table if not exists job(
 id uuid primary key default gen_random_uuid(), project text not null, kind text not null,
 sender text not null, recipient text not null, body text not null, status text default 'pending',
 worker text, lease timestamptz, result text, created timestamptz default now());
create table if not exists secret(
 project text, name text, version integer, ciphertext text not null, wrapped text not null,
 primary key(project,name,version));
create table if not exists policy(
 device uuid references device, name text, mode text check(mode in ('deny','ask','allow','use_only')),
 until_at timestamptz, primary key(device,name));
create table if not exists approval(
 id uuid primary key default gen_random_uuid(), device uuid references device, name text,
 version integer, purpose text, status text default 'pending', expires timestamptz default now()+interval '5 minutes');
create table if not exists audit(
 id bigint generated always as identity primary key, actor text, action text, target text, created timestamptz default now());
create index if not exists entry_lookup on entry(project,kind,created desc);
create index if not exists chunk_source on chunk(source);
create index if not exists job_queue on job(project,status,created);
alter table policy add column if not exists allowed_operation text;
