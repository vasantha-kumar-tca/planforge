#!/bin/sh
# One-shot setup for the LiteLLM proxy (ADR 0029). Runs in the postgres:18 image as the `litellm-setup` compose service.
# 1. Refuse to continue without the two keys, or with weak ones: LiteLLM accepts every request when no master key is set.
# 2. Create the role `litellm` and the database `litellm` if missing, so it also works on an existing volume.
set -eu

fail() {
  echo "LiteLLM setup: $1" >&2
  exit 1
}

min_key_length=32
hint='Copy docs/setup/litellm.env.example to .env.litellm and fill it in (README, "LiteLLM proxy").'

master_key="${LITELLM_MASTER_KEY:-}"
salt_key="${LITELLM_SALT_KEY:-}"

# Both keys are checked for presence and length only; the values are never printed (a too-short key is easy to guess).
[ -n "$master_key" ] || fail "LITELLM_MASTER_KEY is missing. $hint"
case "$master_key" in
  sk-*) ;;
  *) fail "LITELLM_MASTER_KEY must start with sk-. $hint" ;;
esac
[ "${#master_key}" -ge $((3 + min_key_length)) ] ||
  fail "LITELLM_MASTER_KEY must be sk- followed by at least $min_key_length characters. $hint"
[ -n "$salt_key" ] || fail "LITELLM_SALT_KEY is missing. $hint"
[ "${#salt_key}" -ge "$min_key_length" ] ||
  fail "LITELLM_SALT_KEY must be at least $min_key_length characters. $hint"

# The password reaches psql as a variable and is quoted by :'password'; it is never printed.
psql -v ON_ERROR_STOP=1 -v password="$LITELLM_POSTGRES_PASSWORD" --quiet <<'SQL'
SELECT 'CREATE ROLE litellm LOGIN' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'litellm') \gexec
ALTER ROLE litellm WITH LOGIN PASSWORD :'password';
SELECT 'CREATE DATABASE litellm OWNER litellm' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'litellm') \gexec
REVOKE ALL ON DATABASE litellm FROM PUBLIC;
SQL

echo "LiteLLM setup: database litellm is ready."
