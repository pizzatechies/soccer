import type { AdConfig } from './ads';

/**
 * The LevelPlay app keys and ad unit IDs. They are not secrets: every copy of the app carries them.
 *
 * These are the demo keys from LevelPlay's own public demo app, which show test ads and earn nothing. While demo is true, only
 * test builds (TEST_ADS=1) have ads. For the real game, put your own keys here and set demo to false: docs/ads.md has the steps.
 */
export const adKeys: AdConfig = {
  demo: true,
  android: { appKey: '25b63cf85', rewarded: 'syz3d8ekts22q0or', interstitial: 'h3xw38h9214adgxo' },
  ios: { appKey: '25c43a4a5', rewarded: 'l1quzz1xmmdhw5er', interstitial: 'obg6ohwts3y690ks' },
};
