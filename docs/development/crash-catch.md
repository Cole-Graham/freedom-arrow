# Crash catcher (dev builds)

`mod/source/runtime-qa/CrashCatch.cs` writes a minidump when the game reads or writes a bad address inside `GameAssembly.dll` or `UnityPlayer.dll`. It acts once per session. Files: `UserData/FreedomArrow/diagnostics/crash-<session>.txt` and `.dmp`; they go up with the crash report of that session.

- **Test it:** put an empty file `crash-test` into `UserData/FreedomArrow/diagnostics`, then start the game. It crashes on purpose 5 s after the menu.
- **Read it:** the text lists the address and the game-code addresses on the crashed stack. Look them up in the dump of the same game build (RVA). The list can hold old addresses; it is not an exact call chain.

## Machine code of the handler

Assemble with GNU `as`, then `objcopy -O binary -j .text`. The result is 128 bytes, the constant `Code`. The data block follows at byte 128.

```asm
.intel_syntax noprefix
start:
push rbx
sub rsp,0x20
mov rbx,rcx
mov rax,[rcx]
cmp dword ptr [rax],0xC0000005
jne out
mov rax,[rax+0x10]
lea r8,[rip+data]
mov rdx,rax
sub rdx,[r8]
cmp rdx,[r8+8]
jb hit
mov rdx,rax
sub rdx,[r8+16]
cmp rdx,[r8+24]
jae out
hit:
mov eax,1
xchg [r8+32],eax
test eax,eax
jne out
mov [r8+40],rbx
mov eax,gs:[0x48]
mov [r8+48],eax
mov rcx,[r8+56]
call [r8+64]
lea r8,[rip+data]
mov rcx,[r8+72]
mov edx,20000
call [r8+80]
out:
xor eax,eax
add rsp,0x20
pop rbx
ret
.balign 16
data:
```

## Document change log

- 2026-12-30 13:10 PST (America/Los_Angeles) — First version, not tried in the game yet.
