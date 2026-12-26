#pragma once

#include <optional>
#include <string>
#include <string_view>

#include "SwerveCore/Value.h"

namespace Swerve {

/** Reads JSON text. On broken text it returns nothing and says why in Error. For the tests; the game uses Unreal's own reader. */
std::optional<Value> ParseJson(std::string_view Text, std::string* Error);

}  // namespace Swerve
