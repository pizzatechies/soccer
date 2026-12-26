package com.pizzatechies.levelplay;

import androidx.annotation.NonNull;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import com.unity3d.mediation.LevelPlay;
import com.unity3d.mediation.LevelPlayAdError;
import com.unity3d.mediation.LevelPlayAdInfo;
import com.unity3d.mediation.LevelPlayConfiguration;
import com.unity3d.mediation.LevelPlayInitError;
import com.unity3d.mediation.LevelPlayInitListener;
import com.unity3d.mediation.LevelPlayInitRequest;
import com.unity3d.mediation.LevelPlayPrivacySettings;
import com.unity3d.mediation.interstitial.LevelPlayInterstitialAd;
import com.unity3d.mediation.interstitial.LevelPlayInterstitialAdListener;
import com.unity3d.mediation.rewarded.LevelPlayReward;
import com.unity3d.mediation.rewarded.LevelPlayRewardedAd;
import com.unity3d.mediation.rewarded.LevelPlayRewardedAdListener;

/**
 * Loads and shows LevelPlay's ads, and tells the game what happened. Everything that decides whether and when is in the game
 * (src/game/ads.ts).
 */
@CapacitorPlugin(name = "LevelPlay")
public class LevelPlayPlugin extends Plugin {

    private LevelPlayRewardedAd rewarded;
    private LevelPlayInterstitialAd interstitial;

    @PluginMethod
    public void start(PluginCall call) {
        String appKey = call.getString("appKey"), rewardedId = call.getString("rewarded"), interstitialId = call.getString("interstitial");
        if (appKey == null || rewardedId == null || interstitialId == null) {
            call.reject("Keys are missing");
            return;
        }
        getActivity().runOnUiThread(() -> {
            if (rewarded != null) {
                call.resolve();
                return;
            }
            // Before the start, so that no network ever acts without the player's choice.
            setPersonal(Boolean.TRUE.equals(call.getBoolean("personal", false)));
            LevelPlay.init(getContext().getApplicationContext(), new LevelPlayInitRequest.Builder(appKey).build(), new LevelPlayInitListener() {
                @Override
                public void onInitSuccess(@NonNull LevelPlayConfiguration configuration) {
                    if (rewarded == null) makeAds(rewardedId, interstitialId);
                    call.resolve();
                }

                @Override
                public void onInitFailed(@NonNull LevelPlayInitError error) {
                    call.reject(error.getErrorMessage(), String.valueOf(error.getErrorCode()));
                }
            });
        });
    }

    @PluginMethod
    public void choose(PluginCall call) {
        setPersonal(Boolean.TRUE.equals(call.getBoolean("personal", false)));
        call.resolve();
    }

    @PluginMethod
    public void load(PluginCall call) {
        withAds(call, () -> {
            if (isRewarded(call)) rewarded.loadAd();
            else interstitial.loadAd();
        });
    }

    @PluginMethod
    public void show(PluginCall call) {
        withAds(call, () -> {
            boolean pays = isRewarded(call);
            // An ad can go stale between loading and showing.
            if (!(pays ? rewarded.isAdReady() : interstitial.isAdReady())) tell(pays, "showFailed");
            else if (pays) rewarded.showAd(getActivity());
            else interstitial.showAd(getActivity());
        });
    }

    private void withAds(PluginCall call, Runnable run) {
        getActivity().runOnUiThread(() -> {
            if (rewarded == null) {
                call.reject("Not started");
                return;
            }
            run.run();
            call.resolve();
        });
    }

    private static boolean isRewarded(PluginCall call) {
        return "rewarded".equals(call.getString("kind"));
    }

    private static void setPersonal(boolean personal) {
        LevelPlayPrivacySettings.setGDPRConsent(personal);
        // "Do not sell or share my data", for the privacy laws of the states of the US.
        LevelPlayPrivacySettings.setCCPA(!personal);
        // The game is for 13 and over (docs/store/listing.md).
        LevelPlayPrivacySettings.setCOPPA(false);
    }

    private void tell(boolean pays, String what) {
        JSObject event = new JSObject();
        event.put("kind", pays ? "rewarded" : "interstitial");
        event.put("what", what);
        notifyListeners("ad", event);
    }

    private void makeAds(String rewardedId, String interstitialId) {
        rewarded = new LevelPlayRewardedAd(rewardedId);
        rewarded.setListener(new LevelPlayRewardedAdListener() {
            @Override
            public void onAdLoaded(@NonNull LevelPlayAdInfo info) {
                tell(true, "loaded");
            }

            @Override
            public void onAdLoadFailed(@NonNull LevelPlayAdError error) {
                tell(true, "loadFailed");
            }

            @Override
            public void onAdDisplayed(@NonNull LevelPlayAdInfo info) {
                tell(true, "shown");
            }

            @Override
            public void onAdDisplayFailed(@NonNull LevelPlayAdError error, @NonNull LevelPlayAdInfo info) {
                tell(true, "showFailed");
            }

            @Override
            public void onAdRewarded(@NonNull LevelPlayReward reward, @NonNull LevelPlayAdInfo info) {
                tell(true, "rewarded");
            }

            @Override
            public void onAdClosed(@NonNull LevelPlayAdInfo info) {
                tell(true, "closed");
            }
        });
        interstitial = new LevelPlayInterstitialAd(interstitialId);
        interstitial.setListener(new LevelPlayInterstitialAdListener() {
            @Override
            public void onAdLoaded(@NonNull LevelPlayAdInfo info) {
                tell(false, "loaded");
            }

            @Override
            public void onAdLoadFailed(@NonNull LevelPlayAdError error) {
                tell(false, "loadFailed");
            }

            @Override
            public void onAdDisplayed(@NonNull LevelPlayAdInfo info) {
                tell(false, "shown");
            }

            @Override
            public void onAdDisplayFailed(@NonNull LevelPlayAdError error, @NonNull LevelPlayAdInfo info) {
                tell(false, "showFailed");
            }

            @Override
            public void onAdClosed(@NonNull LevelPlayAdInfo info) {
                tell(false, "closed");
            }
        });
    }
}
