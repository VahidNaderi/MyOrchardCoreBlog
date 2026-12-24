
#!/usr/bin/env bash

set -Eeuo pipefail

RELEASE_ID="${1:?Release ID is required}"
ARCHIVE="${2:?Archive path is required}"

ROOT="/var/www/orchard"
RELEASES="$ROOT/releases"
CURRENT="$ROOT/current"
NEW_RELEASE="$RELEASES/$RELEASE_ID"
SERVICE="weblog"
KEEP_RELEASES=5

# Prevent invalid release paths.
if [[ ! "$RELEASE_ID" =~ ^[a-f0-9]{40}-[0-9]+-[0-9]+$ ]]; then
    echo "Invalid release identifier"
    exit 1
fi

# Prevent concurrent deployments on the server.
exec 9>/run/lock/weblog-deploy.lock
flock -n 9 || {
    echo "Another deployment is already running."
    exit 1
}

PREVIOUS_RELEASE=""

if [[ -L "$CURRENT" ]]; then
    PREVIOUS_RELEASE="$(readlink -f "$CURRENT")"
fi

activate_release() {
    local target="$1"

    ln -sfn "$target" "$ROOT/current.next"
    mv -Tf "$ROOT/current.next" "$CURRENT"
}

wait_for_health() {
    local attempt

    for attempt in $(seq 1 24); do
        if systemctl is-active --quiet "$SERVICE" &&
           curl --fail --silent --show-error \
                --max-time 5 \
                http://127.0.0.1:5000/ \
                --output /dev/null; then
            return 0
        fi

        echo "Waiting for application ($attempt/24)..."
        sleep 5
    done

    return 1
}

rollback() {
    echo "Deployment failed. Rolling back application code."

    if [[ -n "$PREVIOUS_RELEASE" ]] &&
       [[ -d "$PREVIOUS_RELEASE" ]]; then

        activate_release "$PREVIOUS_RELEASE"

        systemctl restart "$SERVICE"

        if wait_for_health; then
            echo "Previous release restored."
        else
            echo "Previous release failed its health check."
        fi
    else
        echo "No previous release exists."
        systemctl stop "$SERVICE" || true
        rm -f "$CURRENT"
    fi
}


cleanup_old_releases() {
    local active_release
    local release
    local retained=0
    local -a releases=()

    active_release="$(readlink -f "$CURRENT")" || return 1

    if [[ ! -d "$active_release" ]]; then
        echo "ERROR: Cannot identify active release."
        return 1
    fi

    mapfile -t releases < <(
        find "$RELEASES" \
            -mindepth 1 \
            -maxdepth 1 \
            -type d \
            -printf '%T@ %p\n' |
        sort -nr |
        cut -d' ' -f2-
    )

    echo "Cleaning up old releases..."

    for release in "${releases[@]}"; do

        # Only process directories matching our release ID format.
        if [[ ! "$(basename "$release")" =~ ^[a-f0-9]{40}-[0-9]+-[0-9]+$ ]]; then
            continue
        fi

        retained=$((retained + 1))

        if [[ "$release" == "$active_release" ||
              "$release" == "$PREVIOUS_RELEASE" ]]; then
            echo "Protecting: $release"
            continue
        fi

        if (( retained <= KEEP_RELEASES )); then
            echo "Retaining: $release"
            continue
        fi

        echo "Removing old release: $release"

        rm -rf -- "$release" || return 1
    done

    echo "Release cleanup completed."
}


echo "Deploying release: $RELEASE_ID"

if [[ -e "$NEW_RELEASE" ]]; then
    echo "Release directory already exists."
    exit 1
fi

mkdir -p "$NEW_RELEASE"

tar --extract \
    --gzip \
    --file "$ARCHIVE" \
    --directory "$NEW_RELEASE" \
    --no-same-owner \
    --no-same-permissions

echo "Validating published assemblies..."

test -f "$NEW_RELEASE/Cms.Web.dll"
test -f "$NEW_RELEASE/Vnblog.Commenting.dll"
test -f "$NEW_RELEASE/VahidBlogTheme.dll"

if [[ -e "$NEW_RELEASE/App_Data" ]]; then
    echo "ERROR: Deployment contains persistent data."
    exit 1
fi

# Application binaries are read-only to the service account.
chown -R root:weblog "$NEW_RELEASE"
chmod -R u=rwX,g=rX,o= "$NEW_RELEASE"

# Configure persistent writable sitemap cache.
install -d \
    -o weblog \
    -g weblog \
    -m 750 \
    "$ROOT/shared/sm-cache"

install -d \
    -o root \
    -g weblog \
    -m 750 \
    "$NEW_RELEASE/wwwroot/Default"

rm -rf -- "$NEW_RELEASE/wwwroot/Default/sm-cache"

ln -s \
    "$ROOT/shared/sm-cache" \
    "$NEW_RELEASE/wwwroot/Default/sm-cache"

# Configure persistent writable ImageSharp cache.
install -d \
    -o weblog \
    -g weblog \
    -m 750 \
    "$ROOT/shared/is-cache"

if [[ -L "$NEW_RELEASE/wwwroot/Default/is-cache" ]]; then
    rm -- "$NEW_RELEASE/wwwroot/Default/is-cache"
elif [[ -d "$NEW_RELEASE/wwwroot/Default/is-cache" ]]; then
    rm -rf -- "$NEW_RELEASE/wwwroot/Default/is-cache"
fi

ln -s \
    "$ROOT/shared/is-cache" \
    "$NEW_RELEASE/wwwroot/Default/is-cache"

echo "Activating new release..."
activate_release "$NEW_RELEASE"

if ! systemctl restart "$SERVICE"; then
    rollback
    exit 1
fi

if ! wait_for_health; then
    journalctl -u "$SERVICE" -n 50 --no-pager || true
    rollback
    exit 1
fi

if ! cleanup_old_releases; then
    echo "WARNING: Old release cleanup failed."
fi

echo "Deployment completed successfully."
echo "Active release: $NEW_RELEASE"
