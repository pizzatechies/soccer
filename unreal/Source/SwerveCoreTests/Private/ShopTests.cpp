#include "SwerveCore/Balls.h"
#include "SwerveCore/Save.h"
#include "SwerveCoreTests/Harness.h"

namespace Swerve::ShopTests {

SW_TEST("Save and shop", "buys and equips") {
  SaveData D = NewSave();
  SW_EQ(Shop::TryBuy(D, "midnight"), false);
  D.Coins = 200;
  SW_EQ(Shop::TryBuy(D, "midnight"), true);
  SW_EQ(D.Coins, 50);
  SW_EQ(Shop::TryBuy(D, "midnight"), false);
  SW_EQ(Shop::Equip(D, "midnight"), true);
  SW_EQ(Shop::Equip(D, "gold"), false);
  SW_EQ(BallCatalog::Get("nope").Id, "classic");
}

}  // namespace Swerve::ShopTests
