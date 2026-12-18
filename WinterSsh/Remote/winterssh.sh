# winterssh - server-side helper (installed by `winterssh --install-remote <host>`).
#
# Only active in interactive sessions started through winterssh, which pass a session id in LC_WINTERSSH_ID.
# For those it records the working directory (at every prompt) and the last AI tool started
# (claude/agy, with "-c" added so it resumes) in ~/.cache/winterssh/<id>, so a dropped session can be
# restored exactly. Every other session is left untouched.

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

# _winterssh_run TOOL ARGS... - remembers the tool and how to resume it, then runs it.
_winterssh_run() {
    local tool=$1 arg resume=-c
    shift
    for arg in "$@"; do
        case $arg in -c|--continue|-r|--resume|--conversation) resume= ;; esac
    done
    WINTERSSH_TOOL=$(printf '%q ' "$tool" "$@")
    WINTERSSH_RESUME=$(printf '%q ' "$tool" ${resume:+"$resume"} "$@")
    _winterssh_save
    command "$tool" "$@"
}

claude() { _winterssh_run claude "$@"; }
agy() { _winterssh_run agy "$@"; }

case ";${PROMPT_COMMAND:-};" in
    *";_winterssh_save;"*) ;;
    *) PROMPT_COMMAND="_winterssh_save${PROMPT_COMMAND:+;$PROMPT_COMMAND}" ;;
esac
_winterssh_save
