// Included first by every SwerveCore source file.
#pragma once

// Unreal sets SWERVECORE_API to DLLEXPORT or DLLIMPORT, two words that only its own headers define. The rules include
// none of those headers, so the words are defined here too, with the same text Unreal gives them.
#ifndef DLLEXPORT
#ifdef _MSC_VER
#define DLLEXPORT __declspec(dllexport)
#else
#define DLLEXPORT __attribute__((visibility("default")))
#endif
#endif
#ifndef DLLIMPORT
#ifdef _MSC_VER
#define DLLIMPORT __declspec(dllimport)
#else
#define DLLIMPORT __attribute__((visibility("default")))
#endif
#endif

// The command-line build exports nothing.
#ifndef SWERVECORE_API
#define SWERVECORE_API
#endif

// The rules need the same last digit everywhere, or the same kick could end differently on a phone than on a PC.
// So whatever the build asks for (Unreal's Windows builds ask for fast, inexact maths), sums keep their order here, and
// a multiply and an add are never fused into one step, which phone chips can do. This is the backup: the real switch is
// FPSemantics = Precise in the Build.cs files. Only that stops a compiler from assuming NaN never happens.
#if defined(__clang__)
#pragma float_control(precise, on)
#pragma clang fp contract(off)
#elif defined(_MSC_VER)
#pragma float_control(precise, on)
#pragma fp_contract(off)
#endif
