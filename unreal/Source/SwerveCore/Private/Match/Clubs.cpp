#include "SwerveCore/Config.h"

#include "SwerveCore/Match/Clubs.h"

namespace Swerve::ClubsDetail {

static Club Make(const char* Name, const char* Short, const char* Level, const char* Kit, const char* Trim, const char* Shorts,
                 const char* KeeperKit, double Rating, const char* Stripes = "") {
  return {Short, Name, Short, Level, Kit, Trim, Shorts, Stripes, KeeperKit, Rating};
}

}  // namespace Swerve::ClubsDetail

namespace Swerve::Clubs {

const std::vector<Club>& BuiltIn() {
  using ClubsDetail::Make;
  static const std::vector<Club> All{
      Make("Obsidian FC", "OBS", "HARD", "#20202A", "#B57BFF", "#20202A", "#FFD23F", 1.0),
      Make("Kingsmere United", "KGM", "HARD", "#8C1C3A", "#9FD8FF", "#F4F6F0", "#3BD16F", 0.95, "#9FD8FF"),
      Make("Ironvale City", "IRV", "HARD", "#8A8F98", "#E8483B", "#2B2B33", "#FFD23F", 0.92),
      Make("Highmoor Rangers", "HMR", "HARD", "#2F8A3E", "#F4F6F0", "#F4F6F0", "#FF9A3D", 0.9),
      Make("Saltmarsh Albion", "SAL", "NORMAL", "#FF8A1F", "#1B1B22", "#1B1B22", "#3BD16F", 0.88),
      Make("Westholme Wanderers", "WHW", "NORMAL", "#FFD23F", "#1B1B22", "#1B1B22", "#B57BFF", 0.86, "#1B1B22"),
      Make("Copperfield Town", "CPT", "NORMAL", "#C0602A", "#F4F6F0", "#F4F6F0", "#3BD16F", 0.84),
      Make("Northgate Athletic", "NTH", "NORMAL", "#F4F6F0", "#2F8A3E", "#2F8A3E", "#B57BFF", 0.82),
      Make("Harbour City", "HBC", "", "#2F6BFF", "#FFD23F", "#1B1F3B", "#3BD16F", 0.85),
      Make("Ashcombe Rangers", "ASH", "NORMAL", "#2A2A2E", "#F4F6F0", "#F4F6F0", "#FFD23F", 0.74),
      Make("Thornwick Town", "THW", "NORMAL", "#6B1E2E", "#FFD23F", "#6B1E2E", "#3BD16F", 0.7),
      Make("Greywater FC", "GRW", "EASY", "#C9CFD6", "#1B1F3B", "#1B1F3B", "#FF9A3D", 0.68),
      Make("Port Ellery", "PTE", "EASY", "#1FA6A0", "#F4F6F0", "#1FA6A0", "#FFD23F", 0.66, "#F4F6F0"),
      Make("Redcliffe Rovers", "RED", "EASY", "#E8483B", "#FFFFFF", "#1F4FB5", "#FF9A3D", 0.62, "#FFFFFF"),
      Make("Lanternhill", "LNH", "EASY", "#FF6FA8", "#1B1B22", "#1B1B22", "#3BD16F", 0.6),
      Make("Fernhollow FC", "FRN", "EASY", "#9BE15D", "#1B1F3B", "#1B1F3B", "#B57BFF", 0.58),
  };
  return All;
}

std::vector<Club>& League() {
  static std::vector<Club> Current = BuiltIn();
  return Current;
}

Club& Home() { return *ById("HBC"); }

const std::vector<Club*>& Opponents() {
  static const std::vector<Club*> Three{ById("RED"), ById("NTH"), ById("OBS")};
  return Three;
}

Club* ById(std::string_view Id) {
  for (Club& Each : League())
    if (Each.Id == Id) return &Each;
  return nullptr;
}

std::vector<std::string> StartingDivision(int Division) {
  std::vector<std::string> Ids;
  const std::vector<Club>& All = League();
  for (int I = Division * DivisionSize; I < (Division + 1) * DivisionSize; I++)
    if (I >= 0 && I < static_cast<int>(All.size())) Ids.push_back(All[static_cast<size_t>(I)].Id);
  return Ids;
}

}  // namespace Swerve::Clubs
