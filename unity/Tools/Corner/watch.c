// Parent the Unity process so it can be reaped even if the panel is killed.
// No AppKit, no rendering and no socket I/O in this process.
#include <errno.h>
#include <signal.h>
#include <spawn.h>
#include <sys/wait.h>
#include <unistd.h>

int main(int argc, char **argv, char **env) {
    pid_t panel = getppid(), player;
    if (argc < 2 || panel == 1 || posix_spawn(&player, argv[1], NULL, NULL, argv + 1, env))
        return 1;
    close(STDIN_FILENO); // Only the player keeps its end of the socket.

    int status;
    for (int grace = 0; ; ) {
        pid_t result = waitpid(player, &status, WNOHANG);
        if (result == player) return WIFEXITED(status) ? WEXITSTATUS(status) : 1;
        if (result < 0 && errno != EINTR) return 1;
        // Give Unity time to save and exit on EOF. A hung child may not
        // service the socket or even respond to SIGTERM.
        if (getppid() != panel && ++grace > 3) {
            kill(player, SIGKILL);
            while (waitpid(player, &status, 0) < 0 && errno == EINTR) {}
            return 1;
        }
        sleep(1);
    }
}
