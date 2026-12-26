#include "SwerveCoreTests/Json.h"

#include <charconv>
#include <cmath>
#include <cstdlib>
#include <cstring>

namespace Swerve::JsonDetail {

class Reader {
public:
  Reader(std::string_view InText, std::string& InError) : Text(InText), Error(InError) {}

  std::optional<Value> ReadAll() {
    Value Out;
    if (!ReadValue(Out, 0)) return std::nullopt;
    SkipSpace();
    if (At != Text.size()) {
      Fail("text after the end");
      return std::nullopt;
    }
    return Out;
  }

private:
  std::string_view Text;
  std::string& Error;
  size_t At = 0;

  bool Fail(const char* Why) {
    if (Error.empty()) Error = std::string(Why) + " at character " + std::to_string(At);
    return false;
  }
  void SkipSpace() {
    while (At < Text.size() && (Text[At] == ' ' || Text[At] == '\t' || Text[At] == '\n' || Text[At] == '\r')) At++;
  }
  bool Take(char C) {
    if (At >= Text.size() || Text[At] != C) return false;
    At++;
    return true;
  }
  bool Word(std::string_view Expected) {
    if (Text.substr(At, Expected.size()) != Expected) return Fail("unknown word");
    At += Expected.size();
    return true;
  }

  bool ReadValue(Value& Out, int Depth) {
    if (Depth > 100) return Fail("nested too deeply");
    SkipSpace();
    if (At >= Text.size()) return Fail("ends too soon");
    switch (Text[At]) {
      case '{': return ReadObject(Out, Depth);
      case '[': return ReadArray(Out, Depth);
      case '"': {
        std::string Read;
        if (!ReadString(Read)) return false;
        Out = Value::FromString(std::move(Read));
        return true;
      }
      case 't': Out = Value::FromBool(true); return Word("true");
      case 'f': Out = Value::FromBool(false); return Word("false");
      case 'n': Out = Value::Null(); return Word("null");
      default: return ReadNumber(Out);
    }
  }

  bool ReadNumber(Value& Out) {
    const size_t FirstDigit = At + (Text[At] == '-' ? 1 : 0);
    if (FirstDigit >= Text.size() || Text[FirstDigit] < '0' || Text[FirstDigit] > '9') return Fail("not a value");
    if (Text[FirstDigit] == '0' && FirstDigit + 1 < Text.size() && Text[FirstDigit + 1] >= '0' && Text[FirstDigit + 1] <= '9')
      return Fail("number starting with 0");
    // Not std::from_chars: Android's C++ library doesn't have it for doubles.
    size_t End = At;
    while (End < Text.size() && std::strchr("0123456789+-.eE", Text[End]) != nullptr && Text[End] != '\0') End++;
    const std::string Digits(Text.substr(At, End - At));
    char* Stop = nullptr;
    const double Read = std::strtod(Digits.c_str(), &Stop);
    if (Stop == Digits.c_str() || !std::isfinite(Read)) return Fail("bad number");
    At += static_cast<size_t>(Stop - Digits.c_str());
    Out = Value::FromNumber(Read);
    return true;
  }

  bool ReadHex(uint32_t& Out) {
    if (At + 4 > Text.size()) return Fail("bad \\u escape");
    const auto Result = std::from_chars(Text.data() + At, Text.data() + At + 4, Out, 16);
    if (Result.ec != std::errc() || Result.ptr != Text.data() + At + 4) return Fail("bad \\u escape");
    At += 4;
    return true;
  }

  static void AppendUtf8(std::string& Out, uint32_t Code) {
    const auto Byte = [&Out](uint32_t B) { Out += static_cast<char>(static_cast<unsigned char>(B)); };
    if (Code < 0x80) {
      Byte(Code);
    } else if (Code < 0x800) {
      Byte(0xC0 | (Code >> 6)); Byte(0x80 | (Code & 0x3F));
    } else if (Code < 0x10000) {
      Byte(0xE0 | (Code >> 12)); Byte(0x80 | ((Code >> 6) & 0x3F)); Byte(0x80 | (Code & 0x3F));
    } else {
      Byte(0xF0 | (Code >> 18)); Byte(0x80 | ((Code >> 12) & 0x3F)); Byte(0x80 | ((Code >> 6) & 0x3F)); Byte(0x80 | (Code & 0x3F));
    }
  }

  bool ReadString(std::string& Out) {
    At++;  // the opening quote
    while (At < Text.size()) {
      const char C = Text[At++];
      if (C == '"') return true;
      if (static_cast<unsigned char>(C) < 0x20) return Fail("line break or control character in text");
      if (C != '\\') { Out += C; continue; }
      if (At >= Text.size()) break;
      switch (Text[At++]) {
        case '"': Out += '"'; break;
        case '\\': Out += '\\'; break;
        case '/': Out += '/'; break;
        case 'b': Out += '\b'; break;
        case 'f': Out += '\f'; break;
        case 'n': Out += '\n'; break;
        case 'r': Out += '\r'; break;
        case 't': Out += '\t'; break;
        case 'u': {
          uint32_t Code = 0;
          if (!ReadHex(Code)) return false;
          if (Code >= 0xD800 && Code < 0xDC00) {
            uint32_t Low = 0;
            if (!Take('\\') || !Take('u') || !ReadHex(Low) || Low < 0xDC00 || Low > 0xDFFF) return Fail("half a character");
            Code = 0x10000 + ((Code - 0xD800) << 10) + (Low - 0xDC00);
          }
          AppendUtf8(Out, Code);
          break;
        }
        default: return Fail("unknown escape");
      }
    }
    return Fail("text without an end");
  }

  bool ReadArray(Value& Out, int Depth) {
    At++;
    Out = Value::Array();
    SkipSpace();
    if (Take(']')) return true;
    while (true) {
      Value Item;
      if (!ReadValue(Item, Depth + 1)) return false;
      Out.Add(std::move(Item));
      SkipSpace();
      if (Take(']')) return true;
      if (!Take(',')) return Fail("expected , or ]");
    }
  }

  bool ReadObject(Value& Out, int Depth) {
    At++;
    Out = Value::Object();
    SkipSpace();
    if (Take('}')) return true;
    while (true) {
      SkipSpace();
      if (At >= Text.size() || Text[At] != '"') return Fail("expected a field name");
      std::string Key;
      if (!ReadString(Key)) return false;
      SkipSpace();
      if (!Take(':')) return Fail("expected :");
      Value Item;
      if (!ReadValue(Item, Depth + 1)) return false;
      Out.Set(Key, std::move(Item));
      SkipSpace();
      if (Take('}')) return true;
      if (!Take(',')) return Fail("expected , or }");
    }
  }
};

}  // namespace Swerve::JsonDetail

namespace Swerve {

std::optional<Value> ParseJson(std::string_view Text, std::string* Error) {
  std::string Why;
  auto Out = JsonDetail::Reader(Text, Why).ReadAll();
  if (Error) *Error = Why;
  return Out;
}

}  // namespace Swerve
