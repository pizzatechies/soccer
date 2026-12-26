#include "SwerveCore/Config.h"

#include "SwerveCore/Value.h"

#include <cstdlib>
#include <limits>

#include "SwerveCore/Text.h"

namespace Swerve {

Value Value::Null() { return Value(); }

Value Value::FromBool(bool bIn) {
  Value V;
  V.MyType = Type::Bool;
  V.bTruth = bIn;
  return V;
}

Value Value::FromNumber(double In) {
  Value V;
  V.MyType = Type::Number;
  V.Amount = In;
  return V;
}

Value Value::FromString(std::string In) {
  Value V;
  V.MyType = Type::String;
  V.Text = std::move(In);
  return V;
}

Value Value::Array(std::vector<Value> In) {
  Value V;
  V.MyType = Type::Array;
  V.Children = std::move(In);
  return V;
}

Value Value::Object() {
  Value V;
  V.MyType = Type::Object;
  return V;
}

Value& Value::Add(Value In) {
  if (IsArray()) Children.push_back(std::move(In));
  return *this;
}

Value& Value::Set(std::string_view Key, Value In) {
  if (!IsObject()) return *this;
  if (Value* Old = Get(Key)) {
    *Old = std::move(In);
  } else {
    Names.emplace_back(Key);
    Children.push_back(std::move(In));
  }
  return *this;
}

void Value::Remove(std::string_view Key) {
  for (size_t I = 0; I < Names.size(); I++) {
    if (Names[I] != Key) continue;
    Names.erase(Names.begin() + static_cast<std::ptrdiff_t>(I));
    Children.erase(Children.begin() + static_cast<std::ptrdiff_t>(I));
    return;
  }
}

std::optional<bool> Value::Bool() const { return IsBool() ? std::optional(bTruth) : std::nullopt; }
std::optional<double> Value::Number() const { return IsNumber() ? std::optional(Amount) : std::nullopt; }
std::optional<std::string> Value::String() const { return IsString() ? std::optional(Text) : std::nullopt; }

const Value* Value::Get(std::string_view Key) const {
  for (size_t I = 0; I < Names.size(); I++)
    if (Names[I] == Key) return &Children[I];
  return nullptr;
}

Value* Value::Get(std::string_view Key) { return const_cast<Value*>(static_cast<const Value*>(this)->Get(Key)); }

double Value::ToNumber() const {
  constexpr double NaN = std::numeric_limits<double>::quiet_NaN();
  switch (MyType) {
    case Type::Null: return 0;
    case Type::Bool: return bTruth ? 1 : 0;
    case Type::Number: return Amount;
    case Type::String: {
      const std::string Digits(JsTrim(Text));
      if (Digits.empty()) return 0;
      // strtod also takes words and hexadecimal, so only let through what a decimal number is made of.
      if (Digits.find_first_not_of("0123456789+-.eE") != std::string::npos) return NaN;
      char* End = nullptr;
      const double Parsed = std::strtod(Digits.c_str(), &End);
      return End == Digits.c_str() + Digits.size() ? Parsed : NaN;
    }
    default: return NaN;
  }
}

}  // namespace Swerve
