#include "SwerveCore/Config.h"

#include "SwerveCore/Text.h"

namespace Swerve::TextDetail {

/** The length in bytes of the space at the start of the text, or 0 if it doesn't start with one. */
static size_t LeadingSpace(std::string_view Text) {
  if (Text.empty()) return 0;
  const char C = Text[0];
  if (C == ' ' || (C >= '\t' && C <= '\r')) return 1;
  if (Text.substr(0, 2) == "\xc2\xa0") return 2;  // U+00A0
  const std::string_view Three = Text.substr(0, 3);
  if (Three == "\xe1\x9a\x80" || Three == "\xe2\x80\xa8" || Three == "\xe2\x80\xa9" || Three == "\xe2\x80\xaf" ||
      Three == "\xe2\x81\x9f" || Three == "\xe3\x80\x80" || Three == "\xef\xbb\xbf")
    return 3;  // U+1680, U+2028, U+2029, U+202F, U+205F, U+3000, U+FEFF
  if (Three.size() == 3 && Three.substr(0, 2) == "\xe2\x80" && static_cast<unsigned char>(Three[2]) <= 0x8a) return 3;  // U+2000 to U+200A
  return 0;
}

}  // namespace Swerve::TextDetail

namespace Swerve {

std::string_view JsTrim(std::string_view Text) {
  while (const size_t Space = TextDetail::LeadingSpace(Text)) Text.remove_prefix(Space);
  while (!Text.empty()) {
    // Step back to the start of the last character.
    size_t Start = Text.size() - 1;
    while (Start > 0 && (static_cast<unsigned char>(Text[Start]) & 0xC0) == 0x80) Start--;
    const std::string_view Last = Text.substr(Start);
    if (TextDetail::LeadingSpace(Last) != Last.size()) break;
    Text.remove_suffix(Last.size());
  }
  return Text;
}

}  // namespace Swerve
