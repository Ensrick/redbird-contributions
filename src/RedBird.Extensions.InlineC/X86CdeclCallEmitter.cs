using System;
using Iced.Intel;
using RedBird.X86.Extensions;
using static Iced.Intel.AssemblerRegisters;

namespace RedBird.Extensions.InlineC;

internal static class X86CdeclCallEmitter
{
    private const int GprSaveSize = 7 * 4;
    private const int XmmSaveSize = 8 * 16;

    internal static void Emit(
        Assembler assembler,
        UInt64 target,
        bool preserveEax,
        bool preserveXmm,
        bool preserveFlags,
        NativeCX86Argument[] arguments)
    {
        if (target > UInt32.MaxValue) throw new ArgumentOutOfRangeException(nameof(target));
        if (arguments is null) throw new ArgumentNullException(nameof(arguments));

        int xmmBytes = preserveXmm ? XmmSaveSize : 0;
        int flagsBytes = preserveFlags ? 4 : 0;
        int originalEspOffset = checked(xmmBytes + GprSaveSize + flagsBytes);
        int argumentBytes = checked(arguments.Length * 4);
        int outgoingSpace = checked((argumentBytes + 15) & ~15);
        int frameSize = checked(outgoingSpace + 16);

        if (preserveFlags) assembler.pushfd();
        assembler.PushAllGPR();
        if (preserveXmm) assembler.PushVolatileXMM();

        // Retain the exact saved-state ESP in a private aligned-frame slot. EAX is safe as a
        // scratch register because its original hook-site value is already in the GPR save area.
        assembler.mov(eax, esp);
        assembler.and(esp, -16);
        assembler.sub(esp, frameSize);
        assembler.mov(__dword_ptr[esp + outgoingSpace], eax);

        for (int index = 0; index < arguments.Length; index++)
        {
            NativeCX86Argument argument = arguments[index];
            switch (argument.Kind)
            {
                case NativeCX86ArgumentKind.Register:
                    EmitSavedRegisterLoad(assembler, argument.Register, outgoingSpace, xmmBytes, originalEspOffset);
                    break;
                case NativeCX86ArgumentKind.Immediate:
                    assembler.mov(eax, unchecked((Int32)argument.Value));
                    break;
                case NativeCX86ArgumentKind.OriginalStack:
                    assembler.mov(eax, __dword_ptr[esp + outgoingSpace]);
                    assembler.mov(eax, __dword_ptr[eax + checked(originalEspOffset + ((int)argument.Value * 4))]);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(arguments));
            }
            // Declaration-order slots produce the right-to-left cdecl stack layout: after CALL,
            // the first C parameter is at [ESP+4], backed by outgoing slot zero.
            assembler.mov(__dword_ptr[esp + index * 4], eax);
        }

        assembler.AddUnrestrictedCall(target);
        assembler.mov(esp, __dword_ptr[esp + outgoingSpace]);

        if (preserveXmm) assembler.PopVolatileXMM();
        assembler.pop(ebp); 
        assembler.pop(edi); 
        assembler.pop(esi); 
        assembler.pop(edx);
        assembler.pop(ecx); 
        assembler.pop(ebx);
        if (preserveEax) 
            assembler.pop(eax); 
        else 
            assembler.add(esp, 4);
        if (preserveFlags) assembler.popfd();
    }

    private static void EmitSavedRegisterLoad(
        Assembler assembler,
        AssemblerRegister32 register,
        int savedPointerSlot,
        int xmmBytes,
        int originalEspOffset)
    {
        assembler.mov(eax, __dword_ptr[esp + savedPointerSlot]);
        int offset;
        if (register == ebp) offset = xmmBytes + 0;
        else if (register == edi) offset = xmmBytes + 4;
        else if (register == esi) offset = xmmBytes + 8;
        else if (register == edx) offset = xmmBytes + 12;
        else if (register == ecx) offset = xmmBytes + 16;
        else if (register == ebx) offset = xmmBytes + 20;
        else if (register == eax) offset = xmmBytes + 24;
        else if (register == esp) offset = originalEspOffset;
        else throw new ArgumentException("Only 32-bit general-purpose registers can be passed to an x86 C callback.", nameof(register));

        if (register == esp)
            assembler.add(eax, offset);
        else
            assembler.mov(eax, __dword_ptr[eax + offset]);
    }
}
