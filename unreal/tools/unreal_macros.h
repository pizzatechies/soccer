// Macros Unreal defines everywhere. tools/check.sh compiles the rules with these in place, so a name that
// would clash in Unreal fails here first.
#pragma once
#define check(Expr) { if (!(Expr)) { __builtin_trap(); } }
#define checkf(Expr, ...) { if (!(Expr)) { __builtin_trap(); } }
#define verify(Expr) { if (!(Expr)) { __builtin_trap(); } }
#define ensure(Expr) (!!(Expr))
#define TEXT(Text) L##Text
#define PI (3.1415926535897932f)
#define INDEX_NONE (-1)
#define SMALL_NUMBER (1.e-8f)
#define BIG_NUMBER (3.4e+38f)
#define FORCEINLINE inline
