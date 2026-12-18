# winterssh - server-side helper (installed by `winterssh --install-remote <host>`).
#
# Only active in interactive sessions started through winterssh, which pass a session id in LC_WINTERSSH_ID.
# For those it records the working directory (at every prompt) and the last tool started through
# _winterssh_run (claude and agy below, more in ~/.winterssh.tools) in ~/.cache/winterssh/<id>, so a dropped
# session can be restored exactly. Every other session is left untouched.
#
# This file is replaced when winterssh updates it; put your own tools in ~/.winterssh.tools instead.

case $- in *i*) ;; *) return 0 ;; esac
[ -n "${LC_WINTERSSH_ID:-}" ] || return 0
case $LC_WINTERSSH_ID in *[!A-Za-z0-9]*) return 0 ;; esac

_winterssh_state_dir="$HOME/.cache/winterssh"
mkdir -p "$_winterssh_state_dir" 2>/dev/null || return 0
_winterssh_state_file="$_winterssh_state_dir/$LC_WINTERSSH_ID"
find "$_winterssh_state_dir" -type f -mtime +30 -delete 2>/dev/null

WINTERSSH_DIR=$PWD
WINTERSSH_TOOL=
WINTERSSH_RESUME=
# A restored session continues the state of the session it replaces (same id).
[ -r "$_winterssh_state_file" ] && . "$_winterssh_state_file"

_winterssh_save() {
    WINTERSSH_DIR=$PWD
    {
        printf 'WINTERSSH_DIR=%q\n' "$WINTERSSH_DIR"
        printf 'WINTERSSH_TOOL=%q\n' "$WINTERSSH_TOOL"
        printf 'WINTERSSH_RESUME=%q\n' "$WINTERSSH_RESUME"
    } > "$_winterssh_state_file.tmp" 2>/dev/null && mv -f "$_winterssh_state_file.tmp" "$_winterssh_state_file"
}

# _winterssh_run FLAGS TOOL ARGS... - runs TOOL with ARGS and remembers how to resume it.
#   FLAGS lists the tool's resume flags, separated by '|'. On restore, TOOL is started again with ARGS and the
#   first of FLAGS added - unless ARGS already contain one of them (also as --flag=value), so nothing is doubled.
#   With empty FLAGS the tool is simply started again with the same ARGS.
_winterssh_run() {
    local flags=$1 tool=$2 add arg flag
    local -a known
    shift 2
    IFS='|' read -r -a known <<< "$flags"
    add=${known[0]:-}
    for arg in "$@"; do
        for flag in "${known[@]}"; do
            [ -n "$flag" ] || continue
            case $arg in "$flag"|"$flag"=*) add= ;; esac
        done
    done
    WINTERSSH_TOOL=$(printf '%q ' "$tool" "$@")
    WINTERSSH_RESUME=$(printf '%q ' "$tool" ${add:+"$add"} "$@")
    _winterssh_save
    command "$tool" "$@"
}

claude() { _winterssh_run '-c|--continue|-r|--resume' claude "$@"; }
agy() { _winterssh_run '-c|--continue|-r|--resume|--conversation' agy "$@"; }

# Your own tools, e.g.: mytool() { _winterssh_run '--continue' mytool "$@"; }
[ -r "$HOME/.winterssh.tools" ] && . "$HOME/.winterssh.tools"

case ";${PROMPT_COMMAND:-};" in
    *";_winterssh_save;"*) ;;
    *) PROMPT_COMMAND="_winterssh_save${PROMPT_COMMAND:+;$PROMPT_COMMAND}" ;;
esac
_winterssh_save
