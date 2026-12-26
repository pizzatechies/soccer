// Text helpers that follow JavaScript. All text is UTF-8.
#pragma once

#include <string_view>

#include "SwerveCore/Config.h"

namespace Swerve {

/** Cuts what JavaScript's trim() cuts from both ends: every kind of space and line end, and the byte order mark. */
SWERVECORE_API std::string_view JsTrim(std::string_view Text);

}  // namespace Swerve
