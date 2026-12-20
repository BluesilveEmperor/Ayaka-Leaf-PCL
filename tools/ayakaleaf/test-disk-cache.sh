#!/usr/bin/env bash
# Run from the repository root with Git Bash or GNU bash. Operates only on synthetic data.
set -euo pipefail
script=PCL.Core/Ayakaleaf/Assets/disk-maintenance.sh
temp=$(mktemp -d)
temp=$(cd "$temp" && pwd -P)
[[ -d $temp && $temp != / ]] || exit 1
trap 'rm -rf -- "$temp"' EXIT
export TEST_ROOT=$temp
# Guard the fixture: the production mount point must not exist in the script we run.
sed -e 's/\r$//' -e 's|^volumes=/mnt/wslc-volumes$|volumes=$TEST_ROOT|' \
    -e 's|^    \[\[ -d \$1 .*findmnt.*$|    [[ $1 == "$TEST_ROOT/overleaf_data" ]]|' \
    -e 's/^    df -B1 -P -t ext4 /    echo dummy /' "$script" > "$temp/fixture"
grep -Fqx 'volumes=$TEST_ROOT' "$temp/fixture"
if grep -Eq '(^volumes=/|findmnt)' "$temp/fixture"; then exit 1; fi
root=$temp/overleaf_data
id=aaaaaaaaaaaaaaaaaaaaaaaa
user=bbbbbbbbbbbbbbbbbbbbbbbb
pair=$id-$user
generated=$root/output/$pair/generated-files
old=$generated/17000000001-0000000000000001
last=$generated/17000000002-0000000000000002
recent=$root/cache/$user
mkdir -p "$old" "$last" "$generated/unknown" "$root/history/$id" "$root/ayaka-tls" \
    "$root/compiles/$pair" "$root/compiles/unrelated" "$root/cache/$id" "$recent"
for dir in "$old" "$last" "$generated/unknown" "$root/history/$id" "$root/ayaka-tls" \
        "$root/compiles/$pair" "$root/compiles/unrelated" "$root/cache/$id" "$recent"; do
    printf 'synthetic\n' > "$dir/marker"
done
find "$root" -depth -exec touch -t 202001010101 {} +
touch "$recent/marker"
if ln -s "$root/history" "$root/cache/cccccccccccccccccccccccc" 2>/dev/null; then
    if [[ -L $root/cache/cccccccccccccccccccccccc ]]; then
        echo "testing symlink protection"
    fi
fi
bash "$temp/fixture" scan 24 30 > "$temp/scan"
grep -Fxq 'count=3' "$temp/scan"
[[ -f $old/marker && -f $root/cache/$id/marker ]]
if bash "$temp/fixture" clean 0 30; then exit 1; fi
if bash "$temp/fixture" clean 24 1; then exit 1; fi
bash "$temp/fixture" clean 24 30 > "$temp/clean"
grep -Fxq 'count=3' "$temp/clean"
[[ ! -e $old && ! -e $root/compiles/$pair && ! -e $root/cache/$id ]]
for dir in "$last" "$generated/unknown" "$root/history/$id" "$root/ayaka-tls" "$root/compiles/unrelated" "$recent"; do
    [[ -f $dir/marker ]]
done
bash "$temp/fixture" clean 24 30 | grep -Fx 'count=0'
echo "PASS preview, cleanup, invalid retention, preserved latest build, history, TLS, recent files, idempotency"
