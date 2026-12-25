/*
 * Starts the server on the bundled .NET runtime.
 *
 * Android lets an app execute a file only from its native library directory, where the installer keeps nothing but
 * lib*.so. The stock .NET host expects the application next to itself, so this one takes the paths as arguments.
 *
 * Usage: libmarch7th.so <libhostfxr.so> <.NET root> <application.dll> [arguments...]
 */
#include <dlfcn.h>
#include <stdio.h>
#include <unistd.h>

typedef int (*hostfxr_main_startupinfo_fn)(int argc, const char **argv, const char *host_path,
                                           const char *dotnet_root, const char *app_path);

int main(int argc, char **argv)
{
    if (argc < 4) {
        fprintf(stderr, "usage: %s <libhostfxr.so> <.NET root> <application.dll> [arguments...]\n", argv[0]);
        return 2;
    }

    /* The app stops the server with SIGTERM, and java.lang.Process does not reveal the process ID. */
    printf("%d\n", (int)getpid());
    fflush(stdout);

    void *hostfxr = dlopen(argv[1], RTLD_NOW | RTLD_LOCAL);
    if (hostfxr == NULL) {
        fprintf(stderr, "%s\n", dlerror());
        return 3;
    }

    hostfxr_main_startupinfo_fn run =
        (hostfxr_main_startupinfo_fn)dlsym(hostfxr, "hostfxr_main_startupinfo");
    if (run == NULL) {
        fprintf(stderr, "%s\n", dlerror());
        return 3;
    }

    /* argv[3], the application, takes the place of the host's own name as the first argument. */
    return run(argc - 3, (const char **)argv + 3, argv[0], argv[2], argv[3]);
}
