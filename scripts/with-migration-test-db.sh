#!/usr/bin/env bash

set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ENV_FILE="$ROOT_DIR/.env.test.local"
ADMIN_PASS_FILE="$HOME/.pgpass.domora-test-admin"
TRUSTED_ID_FILE="$ROOT_DIR/.domora-test-cluster-id"
ADMIN_ROLE="domora_test_admin"
APP_ROLE="domora_app"
MAINTENANCE_DB="postgres"
HOST="localhost"
PORT="5432"
PREFIX="domora_migration_test_"

fail() { echo "Migration test database refused: $1" >&2; exit 1; }

valid_name() {
    [[ "$1" =~ ^domora_migration_test_[0-9a-f]{32}$ ]]
}

valid_token() {
    [[ "$1" =~ ^[0-9a-f]{32}$ ]]
}

hash_token() {
    printf '%s' "$1" | LC_ALL=C shasum -a 256 | awk '{print $1}'
}

if [[ "${1:-}" == "--self-test" ]]; then
    valid_name "${PREFIX}0123456789abcdef0123456789abcdef" || exit 1
    valid_token "0123456789abcdef0123456789abcdef" || exit 1
    [[ "$(hash_token "0123456789abcdef0123456789abcdef")" == "3eb1bd439947eb762998e566ccc2e099c791118b2f40579cc4f7da2b5061b7f9" ]] || exit 1
    if valid_token "0123456789ABCDEF0123456789ABCDEF"; then
        echo "Provisioning token validation accepted a malformed token." >&2
        exit 1
    fi
    for rejected in domora_test Domora prod "${PREFIX}../../Domora" "${PREFIX}$(uuidgen 2>/dev/null || echo arbitrary)"; do
        if valid_name "$rejected"; then
            echo "Name validation accepted a protected or arbitrary name." >&2
            exit 1
        fi
    done
    echo "Migration test database name checks passed."
    exit 0
fi

[[ $# -ge 1 ]] || fail "usage: scripts/with-migration-test-db.sh <test-command> [args...]"
scenario="${DOMORA_TENANT_MIGRATION_SCENARIO:-}"
[[ "$scenario" == up || "$scenario" == down ]] || fail "set DOMORA_TENANT_MIGRATION_SCENARIO explicitly to up or down"
[[ -f "$ENV_FILE" && ! -L "$ENV_FILE" ]] || fail "safe test configuration is missing or unsafe"
source "$ROOT_DIR/scripts/test-db-config.sh"
verify_test_config_has_no_admin_settings "$ENV_FILE" || fail "test config includes administrative settings"
set -a
source "$ENV_FILE"
set +a
verify_domora_test_connection_settings || fail "app test connection is not the established localhost domora_test target"

[[ -f "$ADMIN_PASS_FILE" && ! -L "$ADMIN_PASS_FILE" && -r "$ADMIN_PASS_FILE" ]] || fail "dedicated admin password file is unavailable"
[[ "$(stat -f '%Lp' "$ADMIN_PASS_FILE")" == 600 && "$(stat -f '%u' "$ADMIN_PASS_FILE")" == "$(id -u)" ]] || fail "admin password file must be mode 0600 and owned by this user"
[[ -f "$TRUSTED_ID_FILE" && ! -L "$TRUSTED_ID_FILE" && -r "$TRUSTED_ID_FILE" ]] || fail "trusted local cluster identifier is unavailable"
[[ "$(stat -f '%Lp' "$TRUSTED_ID_FILE")" == 600 && "$(stat -f '%u' "$TRUSTED_ID_FILE")" == "$(id -u)" ]] || fail "cluster identifier file must be mode 0600 and owned by this user"
trusted_id="$(<"$TRUSTED_ID_FILE")"
[[ "$trusted_id" =~ ^[0-9]+$ ]] || fail "trusted cluster identifier is malformed"

admin_psql() {
    env -u PGPASSWORD PGPASSFILE="$ADMIN_PASS_FILE" psql -X -v ON_ERROR_STOP=1 \
        -h "$HOST" -p "$PORT" -U "$ADMIN_ROLE" "$@"
}

admin_state="$(admin_psql -At -F '|' -d "$MAINTENANCE_DB" -c \
    "SELECT current_user,current_database(),inet_server_port(),(SELECT system_identifier::text FROM pg_control_system()),(SELECT rolcreatedb::text FROM pg_roles WHERE rolname='domora_test_admin'),(SELECT rolsuper::text FROM pg_roles WHERE rolname='domora_test_admin'),(SELECT rolcreatedb::text FROM pg_roles WHERE rolname='domora_app'),(SELECT rolsuper::text FROM pg_roles WHERE rolname='domora_app'),EXISTS(SELECT 1 FROM pg_database WHERE datname='Domora')::text,COALESCE((SELECT pg_get_userbyid(datdba) FROM pg_database WHERE datname='Domora'),'')")" || fail "admin identity query failed"
IFS='|' read -r live_role live_db live_port live_cluster admin_createdb admin_super app_createdb app_super prod_exists prod_owner <<< "$admin_state"
[[ "$live_role" == "$ADMIN_ROLE" && "$live_db" == "$MAINTENANCE_DB" && "$live_port" == "$PORT" ]] || fail "admin identity is not the expected local maintenance connection"
[[ "$live_cluster" == "$trusted_id" ]] || fail "server cluster identifier differs from the trusted local identifier"
[[ "$admin_createdb" == true && "$admin_super" == false && "$app_createdb" == false && "$app_super" == false ]] || fail "database role privilege assumptions do not match"
[[ "$prod_exists" == true && "$prod_owner" == "karuabrian" ]] || fail "protected development database identity is unexpected"

app_maintenance="$(PGPASSWORD="$DOMORA_TEST_PASSWORD" psql -X -v ON_ERROR_STOP=1 -At \
    -h "$HOST" -p "$PORT" -U "$APP_ROLE" -d "$MAINTENANCE_DB" \
    -c "SELECT current_user || '|' || current_database() || '|' || inet_server_port()")" || fail "app credential maintenance probe failed"
[[ "$app_maintenance" == "domora_app|postgres|5432" ]] || fail "app identity probe did not match"

command -v uuidgen >/dev/null || fail "uuidgen is required for unique disposable database names"
command -v shasum >/dev/null || fail "shasum is required to create provisioning markers"
uuid="$(uuidgen | tr '[:upper:]-' '[:lower:]_')"
uuid="${uuid//_/}"
db_name="${PREFIX}${uuid}"
valid_name "$db_name" || fail "generated database name failed its own validation"
provisioning_token="$(uuidgen | tr '[:upper:]-' '[:lower:]_')"
provisioning_token="${provisioning_token//_/}"
valid_token "$provisioning_token" || fail "generated provisioning token failed its own validation"
provisioning_marker_hash="$(hash_token "$provisioning_token")"
[[ "$provisioning_marker_hash" =~ ^[0-9a-f]{64}$ ]] || fail "provisioning marker hash generation failed"
if admin_psql -At -d "$MAINTENANCE_DB" -c "SELECT EXISTS(SELECT 1 FROM pg_database WHERE datname='$db_name')" | grep -qx t; then
    fail "generated database name already exists; refusing to reuse it"
fi

created=false
cleanup() {
    local state role db owner cluster exists
    [[ "$created" == true ]] || return 0
    state="$(admin_psql -At -F '|' -d "$MAINTENANCE_DB" -c \
        "SELECT current_user || '|' || current_database() || '|' || COALESCE((SELECT pg_get_userbyid(datdba) FROM pg_database WHERE datname='$db_name'),'') || '|' || (SELECT system_identifier::text FROM pg_control_system()) || '|' || EXISTS(SELECT 1 FROM pg_database WHERE datname='$db_name')" 2>/dev/null)" || { echo "Cleanup refused: cannot verify disposable database identity; database left intact: $db_name" >&2; return 1; }
    IFS='|' read -r role db owner cluster exists <<< "$state"
    if [[ "$role" != "$ADMIN_ROLE" || "$db" != "$MAINTENANCE_DB" || "$owner" != "$ADMIN_ROLE" || "$cluster" != "$trusted_id" || "$exists" != true ]]; then
        echo "Cleanup refused: disposable database ownership or server identity changed; database left intact: $db_name" >&2
        return 1
    fi
    env -u PGPASSWORD PGPASSFILE="$ADMIN_PASS_FILE" dropdb --if-exists --host="$HOST" --port="$PORT" \
        --username="$ADMIN_ROLE" --maintenance-db="$MAINTENANCE_DB" "$db_name" || {
            echo "Cleanup failed; inspect only this disposable database: $db_name" >&2; return 1;
        }
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

env -u PGPASSWORD PGPASSFILE="$ADMIN_PASS_FILE" createdb --host="$HOST" --port="$PORT" \
    --username="$ADMIN_ROLE" --maintenance-db="$MAINTENANCE_DB" --template=template0 \
    --owner="$ADMIN_ROLE" "$db_name" || fail "database creation failed"
created=true
admin_psql -d "$MAINTENANCE_DB" -c "GRANT CONNECT ON DATABASE \"$db_name\" TO $APP_ROLE" >/dev/null
admin_psql -d "$db_name" -c "GRANT USAGE, CREATE ON SCHEMA public TO $APP_ROLE" >/dev/null || fail "could not grant app schema access"
admin_psql -d "$db_name" -c \
    "CREATE TABLE public.domora_migration_provisioning_marker (id integer PRIMARY KEY CHECK (id = 1), token_hash text NOT NULL CHECK (length(token_hash) = 64)); INSERT INTO public.domora_migration_provisioning_marker (id, token_hash) VALUES (1, '$provisioning_marker_hash'); GRANT SELECT ON TABLE public.domora_migration_provisioning_marker TO $APP_ROLE;" \
    >/dev/null || fail "could not create disposable database provisioning marker"

app_state="$(PGPASSWORD="$DOMORA_TEST_PASSWORD" psql -X -v ON_ERROR_STOP=1 -At \
    -h "$HOST" -p "$PORT" -U "$APP_ROLE" -d "$db_name" \
    -c "SELECT current_database() || '|' || current_user || '|' || inet_server_port()")" || fail "disposable app identity query failed"
[[ "$app_state" == "$db_name|domora_app|5432" ]] || fail "application connection identity does not match generated database"

app_connection="${DomoraTest}"
found_database=false
IFS=';' read -r -a parts <<< "$app_connection"
app_connection=""
for part in "${parts[@]}"; do
    key="${part%%=*}"
    value="${part#*=}"
    key_lower="$(printf '%s' "$key" | tr '[:upper:]' '[:lower:]')"
    if [[ "$key_lower" == database || "$key_lower" == 'initial catalog' ]]; then
        [[ "$found_database" == false ]] || fail "duplicate database key in app connection string"
        part="${key}=${db_name}"
        found_database=true
    fi
    [[ -z "$app_connection" ]] || app_connection+=';'
    app_connection+="$part"
done
[[ "$found_database" == true ]] || fail "app connection string has no database field"

echo "Running isolated migration tests against a verified disposable database."
DomoraTest="$app_connection" ConnectionStrings__DomoraTest="$app_connection" \
    DOMORA_TENANT_MIGRATION_DATABASE="$db_name" DOMORA_TENANT_MIGRATION_SCENARIO="$scenario" \
    DOMORA_TENANT_MIGRATION_PROVISIONING_TOKEN="$provisioning_token" "$@"
