// Compatibility stubs for symbols referenced on Switch but absent from newlib/libnx,
// or pulled in by code paths that are meaningless on a console.
//
// 1. POSIX process/user/signal functions referenced by the .NET PAL (libSystem.Native).
//    Celeste64's Program.HandleError calls Process.Start (to open the error log), which
//    drags in the Unix process-spawn/credential code. None of it runs on Switch; these
//    stubs let it link and fail benignly. Signatures use plain int/void* — C linkage
//    matches by name only, so exact POSIX types are unnecessary (and avoid header clashes).
//
// 2. FosterGetDevice_D3D11 — Foster's renderer dispatch references the D3D11 backend
//    unconditionally, but we only build the OpenGL backend on Switch. Return false so the
//    selector never picks it.

#include <errno.h>
#include <stdint.h>

// Declared manually instead of via <unistd.h>/<fcntl.h>: those headers transitively
// pull in <signal.h>/<sys/wait.h>/<pwd.h> whose real prototypes for the POSIX stubs
// below (pthread_sigmask, vfork, waitid, ...) would conflict with our simplified ones.
extern int dup(int oldfd);
extern int open(const char *path, int flags, ...);
// newlib fcntl flag values (sys/_default_fcntl.h).
#define SW_O_RDWR   2
#define SW_O_CREAT  0x0200
#define SW_O_APPEND 0x0008

int pthread_sigmask(int how, const void *set, void *oldset) { (void)how; (void)set; (void)oldset; return 0; }
int sigfillset(void *set) { (void)set; return 0; }

int vfork(void) { errno = ENOSYS; return -1; }
int waitid(int idtype, int id, void *infop, int options) { (void)idtype; (void)id; (void)infop; (void)options; errno = ENOSYS; return -1; }

int setuid(unsigned int uid) { (void)uid; return 0; }
int setgid(unsigned int gid) { (void)gid; return 0; }
int setgroups(unsigned long size, const unsigned int *list) { (void)size; (void)list; return 0; }

int getpwnam_r(const char *name, void *pwd, char *buf, unsigned long buflen, void **result)
{ (void)name; (void)pwd; (void)buf; (void)buflen; if (result) *result = 0; return 0; }

int getgrouplist(const char *user, unsigned int group, unsigned int *groups, int *ngroups)
{ (void)user; (void)group; (void)groups; if (ngroups) *ngroups = 0; return 0; }

// Foster D3D11 backend is not built on Switch (OpenGL only).
int FosterGetDevice_D3D11(void *device) { (void)device; return 0; }

// No terminal on Switch. Returning 0 makes .NET treat stdin/stdout/stderr as
// "redirected" (cosmetic — keeps Console.IsOutputRedirected honest).
int isatty(int fd) { (void)fd; return 0; }

// .NET 8 ConsolePal.EnsureInitializedCore ALWAYS calls this (for signal handling),
// regardless of redirection. The real implementation in libSystem.Native sets up
// SIGCHLD/SIGWINCH/termios, which fail with ENOSYS on Switch -> it returns false ->
// ConsolePal throws Win32Exception(88) "Function not implemented", unhandled at the
// first Log.Info/Console.WriteLine in Program.Main -> FailFast. We have no terminal
// or POSIX signals to configure; report success. Console writes still flow through
// __wrap_write -> boot.log. (Linked before libSystem.Native.a, so this shadows it.)
int SystemNative_InitializeTerminalAndSignalHandling(void) { return 1; }

// On Switch (hbl) the std descriptors 0/1/2 are not valid OS file descriptors,
// so .NET's ConsolePal.OpenStandard{Output,Error,Input}() -> dup(STDx_FILENO)
// fails with EBADF and the first Console.WriteLine throws IOException("Bad file
// number") -> UnauthorizedAccessException. Hand back a real fd to a log file for
// the std descriptors so the whole Console stack (dup/fstat/write) works on a
// regular file; writes land in console.log. Any other fd dups normally.
intptr_t SystemNative_Dup(intptr_t oldfd)
{
	if (oldfd >= 0 && oldfd <= 2)
	{
		int fd = open("sdmc:/switch/celeste64/native_stderr.log",
		              SW_O_RDWR | SW_O_CREAT | SW_O_APPEND, 0644);
		if (fd >= 0) return (intptr_t)fd;
	}
	return (intptr_t)dup((int)oldfd);
}
