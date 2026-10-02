using System;
using Iced.Intel;
using RedBird.X64.Extensions;
using static Iced.Intel.AssemblerRegisters;

namespace RedBird.Extensions.InlineC;

internal static class SystemVCallEmitter
{
    internal static void Emit(Assembler assembler, UInt64 target, Action<Assembler> prepare, bool preserveRax, bool preserveXmm, bool preserveFlags)
    {
        // Move below the 128-byte System V red zone before writing any saved state.
        assembler.sub(rsp, 128);
        if (preserveFlags) assembler.pushfq();
        if (preserveRax) assembler.push(rax);
        assembler.push(rcx); 
        assembler.push(rdx); 
        assembler.push(rsi); 
        assembler.push(rdi);
        assembler.push(r8); 
        assembler.push(r9); 
        assembler.push(r10); 
        assembler.push(r11);

        if (preserveXmm)
        {
            assembler.sub(rsp, 256);
            assembler.movdqu(__xmmword_ptr[rsp + 0x00], xmm0);  
            assembler.movdqu(__xmmword_ptr[rsp + 0x10], xmm1);
            assembler.movdqu(__xmmword_ptr[rsp + 0x20], xmm2);  
            assembler.movdqu(__xmmword_ptr[rsp + 0x30], xmm3);
            assembler.movdqu(__xmmword_ptr[rsp + 0x40], xmm4);  
            assembler.movdqu(__xmmword_ptr[rsp + 0x50], xmm5);
            assembler.movdqu(__xmmword_ptr[rsp + 0x60], xmm6);  
            assembler.movdqu(__xmmword_ptr[rsp + 0x70], xmm7);
            assembler.movdqu(__xmmword_ptr[rsp + 0x80], xmm8);  
            assembler.movdqu(__xmmword_ptr[rsp + 0x90], xmm9);
            assembler.movdqu(__xmmword_ptr[rsp + 0xA0], xmm10); 
            assembler.movdqu(__xmmword_ptr[rsp + 0xB0], xmm11);
            assembler.movdqu(__xmmword_ptr[rsp + 0xC0], xmm12); 
            assembler.movdqu(__xmmword_ptr[rsp + 0xD0], xmm13);
            assembler.movdqu(__xmmword_ptr[rsp + 0xE0], xmm14); 
            assembler.movdqu(__xmmword_ptr[rsp + 0xF0], xmm15);
        }

        prepare(assembler);
        assembler.mov(r11, rsp);
        assembler.and(rsp, -16);
        assembler.sub(rsp, 16);
        assembler.mov(__qword_ptr[rsp], r11);
        assembler.AddUnrestrictedCall(target);
        assembler.mov(rsp, __qword_ptr[rsp]);

        if (preserveXmm)
        {
            assembler.movdqu(xmm0, __xmmword_ptr[rsp + 0x00]);  
            assembler.movdqu(xmm1, __xmmword_ptr[rsp + 0x10]);
            assembler.movdqu(xmm2, __xmmword_ptr[rsp + 0x20]);  
            assembler.movdqu(xmm3, __xmmword_ptr[rsp + 0x30]);
            assembler.movdqu(xmm4, __xmmword_ptr[rsp + 0x40]);  
            assembler.movdqu(xmm5, __xmmword_ptr[rsp + 0x50]);
            assembler.movdqu(xmm6, __xmmword_ptr[rsp + 0x60]);  
            assembler.movdqu(xmm7, __xmmword_ptr[rsp + 0x70]);
            assembler.movdqu(xmm8, __xmmword_ptr[rsp + 0x80]);  
            assembler.movdqu(xmm9, __xmmword_ptr[rsp + 0x90]);
            assembler.movdqu(xmm10, __xmmword_ptr[rsp + 0xA0]); 
            assembler.movdqu(xmm11, __xmmword_ptr[rsp + 0xB0]);
            assembler.movdqu(xmm12, __xmmword_ptr[rsp + 0xC0]); 
            assembler.movdqu(xmm13, __xmmword_ptr[rsp + 0xD0]);
            assembler.movdqu(xmm14, __xmmword_ptr[rsp + 0xE0]); 
            assembler.movdqu(xmm15, __xmmword_ptr[rsp + 0xF0]);
            assembler.add(rsp, 256);
        }

        assembler.pop(r11); 
        assembler.pop(r10); 
        assembler.pop(r9); 
        assembler.pop(r8);
        assembler.pop(rdi); 
        assembler.pop(rsi); 
        assembler.pop(rdx); 
        assembler.pop(rcx);
        if (preserveRax) assembler.pop(rax);
        if (preserveFlags) assembler.popfq();
        assembler.add(rsp, 128);
    }
}
