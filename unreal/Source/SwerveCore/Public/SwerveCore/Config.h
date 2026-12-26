// Included first by every SwerveCore source file.
#pragma once

// Unreal defines this for the module, to export it from the editor's library. The command-line build doesn't need it.
#ifndef SWERVECORE_API
#define SWERVECORE_API
#endif

// Phone chips can fuse a multiply and an add into one step with a different last digit. That would let the
// same kick end differently on a phone than on a PC, so it is turned off for all of the rules.
#if defined(__clang__)
#pragma clang fp contract(off)
#elif defined(_MSC_VER)
#pragma fp_contract(off)
#endif
