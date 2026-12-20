#!/bin/bash
# Executed in the WSLC session, never in a project container. No caller-supplied paths.
set -eu -o pipefail
export LC_ALL=C
mode=$1
hours=$2
minutes=$3
[[ $hours =~ ^[1-9][0-9]{0,2}$ && $minutes =~ ^[1-9][0-9]?$ ]] || exit 2
(( hours <= 168 && minutes >= 5 && minutes <= 90 )) || exit 2
volumes=/mnt/wslc-volumes
root=$volumes/overleaf_data
mounted() {
    [[ -d $1 && ! -L $1 ]] && findmnt -rn -t ext4 -M "$1" -o TARGET | grep -Fxq -- "$1"
}
# A VM may have unrelated filesystems. Never invoke fstrim -a.
if [[ $mode == trim ]]; then
    status=0
    for dir in /var/lib/docker "$volumes"/{overleaf_data,overleaf_logs,mongo_data,redis_data,git_bridge_data}; do
        if mounted "$dir"; then fstrim "$dir" || status=1; fi
    done
    echo "done=$status"
    exit "$status"
fi
[[ $mode == scan || $mode == clean ]] || exit 2
if [[ $mode == scan ]]; then
    df -B1 -P -t ext4 | awk '
        $6=="/var/lib/docker" {print "fs.storage=" $3}
        $6~/^\/mnt\/wslc-volumes\/(overleaf_data|overleaf_logs|mongo_data|redis_data|git_bridge_data)$/ {
            sub(/^.*\//, "", $6); print "fs." $6 "=" $3
        }'
fi
if ! mounted "$root"; then
    [[ $mode == scan ]] || exit 3
    echo done=0
    exit 0
fi
cd -P -- "$root"
[[ $PWD == "$root" ]] || exit 3
shopt -s nullglob
now=$(date +%s)
work_cutoff=$((now - hours * 3600))
output_cutoff=$((now - minutes * 60))
bytes=0
count=0
# Don't follow symlinks, touch other devices, or remove recently modified children.
# Stopped containers are required by the host before 'clean' is ever sent.
candidate() {
    local dir=$1 cutoff=$2 unsafe size
    [[ -d $dir && ! -L $dir ]] || return 0
    [[ $(stat -c %d -- "$dir") == "$(stat -c %d .)" ]] || return 0
    if ! unsafe=$(find "$dir" -xdev \( -newermt "@$cutoff" -o -type l -o \( -type f -links +1 \) \) -print -quit); then return 0; fi
    [[ -z $unsafe ]] || return 0
    size=$(du -sxB1 -- "$dir" | cut -f1) || return 0
    if [[ $mode == clean ]]; then
        find "$dir" -xdev -depth -delete
    fi
    bytes=$((bytes + size))
    count=$((count + 1))
}
for area in compiles cache output history; do
    [[ -d $area && ! -L $area ]] || continue
    if [[ $mode == scan ]]; then
        if size=$(du -sxB1 -- "$area" | cut -f1); then echo "data.$area=$size"; fi
    fi
    # history is measured only. No other data directories are traversed for deletion.
    [[ $area != history ]] || continue
    for project in "$area"/*; do
        [[ -d $project && ! -L $project ]] || continue
        id=${project##*/}
        [[ $id =~ ^[0-9a-f]{24}(-[0-9a-f]{24})?$ ]] || continue
        if [[ $area != output ]]; then
            candidate "$project" "$work_cutoff"
            continue
        fi
        generated=$project/generated-files
        [[ -d $generated && ! -L $generated ]] || continue
        # CLSI build IDs are hex milliseconds + '-' + eight random bytes.
        # Always preserve the newest valid build for each project/user.
        previous=
        for build in "$generated"/*; do
            [[ -d $build && ! -L $build && ${build##*/} =~ ^([0-9a-f]{11})-[0-9a-f]{16}$ ]] || continue
            build_time=$((16#${BASH_REMATCH[1]} / 1000))
            if [[ -n $previous ]] && (( previous_time < output_cutoff )); then
                candidate "$previous" "$output_cutoff"
            fi
            previous_time=$build_time
            previous=$build
        done
    done
done
echo "eligible=$bytes"
echo "count=$count"
echo done=0
