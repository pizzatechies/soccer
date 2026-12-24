/** A club: names, kit colours (#RRGGBB) and an overall rating from about 0.55 to 1. A team file can change all but the id. */
export interface Club {
  /** The fixed id saves and fixtures use. It never changes, even when the club is renamed. */
  id: string;
  name: string;
  /** The code shown on the scoreboard. */
  short: string;
  level: string;
  kit: string;
  trim: string;
  shorts: string;
  /** The colour of the shirt's vertical stripes, or '' for a plain shirt. */
  stripes: string;
  keeperKit: string;
  rating: number;
}

const c = (name: string, short: string, level: string, kit: string, trim: string, shorts: string, keeperKit: string, rating: number, stripes = ''): Club =>
  ({ id: short, name, short, level, kit, trim, shorts, stripes, keeperKit, rating });

const home = c('Harbour City', 'HBC', '', '#2F6BFF', '#FFD23F', '#1B1F3B', '#3BD16F', 0.85);
const redcliffe = c('Redcliffe Rovers', 'RED', 'EASY', '#E8483B', '#FFFFFF', '#1F4FB5', '#FF9A3D', 0.62, '#FFFFFF');
const northgate = c('Northgate Athletic', 'NTH', 'NORMAL', '#F4F6F0', '#2F8A3E', '#2F8A3E', '#B57BFF', 0.82);
const obsidian = c('Obsidian FC', 'OBS', 'HARD', '#20202A', '#B57BFF', '#20202A', '#FFD23F', 1.0);

/** Every club in the game. The built-in ones are made up. You are Harbour City, the only blue side. */
export const Clubs = {
  divisionSize: 8,
  home,
  /** Quick Match's three opponents, easy to hard. */
  opponents: [redcliffe, northgate, obsidian],
  /** All sixteen league clubs, Harbour City included: Division One's starting eight, then Division Two's. */
  league: [
    obsidian,
    c('Kingsmere United', 'KGM', 'HARD', '#8C1C3A', '#9FD8FF', '#F4F6F0', '#3BD16F', 0.95, '#9FD8FF'),
    c('Ironvale City', 'IRV', 'HARD', '#8A8F98', '#E8483B', '#2B2B33', '#FFD23F', 0.92),
    c('Highmoor Rangers', 'HMR', 'HARD', '#2F8A3E', '#F4F6F0', '#F4F6F0', '#FF9A3D', 0.9),
    c('Saltmarsh Albion', 'SAL', 'NORMAL', '#FF8A1F', '#1B1B22', '#1B1B22', '#3BD16F', 0.88),
    c('Westholme Wanderers', 'WHW', 'NORMAL', '#FFD23F', '#1B1B22', '#1B1B22', '#B57BFF', 0.86, '#1B1B22'),
    c('Copperfield Town', 'CPT', 'NORMAL', '#C0602A', '#F4F6F0', '#F4F6F0', '#3BD16F', 0.84),
    northgate,
    home,
    c('Ashcombe Rangers', 'ASH', 'NORMAL', '#2A2A2E', '#F4F6F0', '#F4F6F0', '#FFD23F', 0.74),
    c('Thornwick Town', 'THW', 'NORMAL', '#6B1E2E', '#FFD23F', '#6B1E2E', '#3BD16F', 0.7),
    c('Greywater FC', 'GRW', 'EASY', '#C9CFD6', '#1B1F3B', '#1B1F3B', '#FF9A3D', 0.68),
    c('Port Ellery', 'PTE', 'EASY', '#1FA6A0', '#F4F6F0', '#1FA6A0', '#FFD23F', 0.66, '#F4F6F0'),
    redcliffe,
    c('Lanternhill', 'LNH', 'EASY', '#FF6FA8', '#1B1B22', '#1B1B22', '#3BD16F', 0.6),
    c('Fernhollow FC', 'FRN', 'EASY', '#9BE15D', '#1B1F3B', '#1B1F3B', '#B57BFF', 0.58),
  ] as Club[],
  /** The league club with this id, or null. */
  byId(id: string | null | undefined): Club | null {
    return id ? Clubs.league.find((x) => x.id === id) ?? null : null;
  },
  /** The club ids in a division at the start of a career (0 = Division One, 1 = Division Two). */
  startingDivision(division: number): string[] {
    return Clubs.league.slice(division * 8, division * 8 + 8).map((x) => x.id);
  },
};
