// A value of any JSON shape: what the TypeScript game calls `unknown`. Saves and team files arrive as one of
// these, and the rules decide what in it can be trusted. Reading JSON text is left to the caller.
#pragma once

#include <cstdint>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "SwerveCore/Config.h"

namespace Swerve {

struct SWERVECORE_API Value {
  enum class Type : uint8_t { Null, Bool, Number, String, Array, Object };

  static Value Null();
  static Value FromBool(bool bIn);
  static Value FromNumber(double In);
  static Value FromString(std::string In);
  static Value Array(std::vector<Value> In = {});
  static Value Object();

  /** Adds to the end of an array. */
  Value& Add(Value In);
  /** Sets a field of an object, keeping the order fields were first set in. */
  Value& Set(std::string_view Key, Value In);
  /** Takes a field out of an object. */
  void Remove(std::string_view Key);

  Type Kind() const { return MyType; }
  bool IsNull() const { return MyType == Type::Null; }
  bool IsBool() const { return MyType == Type::Bool; }
  bool IsNumber() const { return MyType == Type::Number; }
  bool IsString() const { return MyType == Type::String; }
  bool IsArray() const { return MyType == Type::Array; }
  bool IsObject() const { return MyType == Type::Object; }

  std::optional<bool> Bool() const;
  std::optional<double> Number() const;
  std::optional<std::string> String() const;
  /** An array's items or an object's values; empty for anything else. */
  const std::vector<Value>& Items() const { return Children; }
  std::vector<Value>& Items() { return Children; }
  /** An object's field names, in the same order as Items(). */
  const std::vector<std::string>& Keys() const { return Names; }
  /** An object's field, or nullptr if it isn't there or this isn't an object. */
  const Value* Get(std::string_view Key) const;
  Value* Get(std::string_view Key);

  /** What JavaScript's Number() gives for a number, a boolean, null or text holding a decimal number; NaN otherwise. */
  double ToNumber() const;

private:
  Type MyType = Type::Null;
  bool bTruth = false;
  double Amount = 0;
  std::string Text;
  std::vector<Value> Children;
  std::vector<std::string> Names;
};

}  // namespace Swerve
