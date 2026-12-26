import AppTrackingTransparency
import Capacitor
import Foundation
import IronSource

/// Loads and shows LevelPlay's ads, and tells the game what happened. Everything that decides whether and when is in the game
/// (src/game/ads.ts).
@objc(LevelPlayPlugin)
public class LevelPlayPlugin: CAPPlugin, CAPBridgedPlugin {
    public let identifier = "LevelPlayPlugin"
    public let jsName = "LevelPlay"
    public let pluginMethods: [CAPPluginMethod] = [
        CAPPluginMethod(name: "start", returnType: CAPPluginReturnPromise),
        CAPPluginMethod(name: "choose", returnType: CAPPluginReturnPromise),
        CAPPluginMethod(name: "load", returnType: CAPPluginReturnPromise),
        CAPPluginMethod(name: "show", returnType: CAPPluginReturnPromise),
        CAPPluginMethod(name: "track", returnType: CAPPluginReturnPromise)
    ]

    private var rewarded: LPMRewardedAd?
    private var interstitial: LPMInterstitialAd?
    // LevelPlay doesn't keep its listeners, so they have to live here.
    private lazy var rewardedEars = RewardedEars { [weak self] in self?.tell("rewarded", $0) }
    private lazy var interstitialEars = InterstitialEars { [weak self] in self?.tell("interstitial", $0) }

    @objc func start(_ call: CAPPluginCall) {
        guard let appKey = call.getString("appKey"), let rewardedId = call.getString("rewarded"),
              let interstitialId = call.getString("interstitial") else {
            call.reject("Keys are missing")
            return
        }
        let personal = call.getBool("personal", false)
        DispatchQueue.main.async {
            if self.rewarded != nil {
                call.resolve()
                return
            }
            // Before the start, so that no network ever acts without the player's choice.
            self.setPersonal(personal)
            let request = LPMInitRequestBuilder(appKey: appKey).build()
            LevelPlay.initWith(request) { _, error in
                DispatchQueue.main.async {
                    if let error = error {
                        call.reject(error.localizedDescription)
                        return
                    }
                    if self.rewarded == nil { self.makeAds(rewardedId, interstitialId) }
                    call.resolve()
                }
            }
        }
    }

    @objc func choose(_ call: CAPPluginCall) {
        setPersonal(call.getBool("personal", false))
        call.resolve()
    }

    @objc func load(_ call: CAPPluginCall) {
        withAds(call) { rewarded, interstitial in
            if call.getString("kind") == "rewarded" { rewarded.loadAd() } else { interstitial.loadAd() }
        }
    }

    @objc func show(_ call: CAPPluginCall) {
        withAds(call) { rewarded, interstitial in
            let kind = call.getString("kind") == "rewarded" ? "rewarded" : "interstitial"
            // An ad can go stale between loading and showing.
            guard let screen = self.bridge?.viewController,
                  kind == "rewarded" ? rewarded.isAdReady() : interstitial.isAdReady() else {
                self.tell(kind, "showFailed")
                return
            }
            if kind == "rewarded" {
                rewarded.showAd(viewController: screen, placementName: nil)
            } else {
                interstitial.showAd(viewController: screen, placementName: nil)
            }
        }
    }

    /// Apple's own question. It appears once; after that this gives the answer from the iPhone's Settings.
    @objc func track(_ call: CAPPluginCall) {
        DispatchQueue.main.async {
            ATTrackingManager.requestTrackingAuthorization { status in
                call.resolve(["allowed": status == .authorized])
            }
        }
    }

    private func withAds(_ call: CAPPluginCall, _ run: @escaping (LPMRewardedAd, LPMInterstitialAd) -> Void) {
        DispatchQueue.main.async {
            guard let rewarded = self.rewarded, let interstitial = self.interstitial else {
                call.reject("Not started")
                return
            }
            run(rewarded, interstitial)
            call.resolve()
        }
    }

    private func setPersonal(_ personal: Bool) {
        // The player may have changed their mind in the iPhone's Settings since they answered.
        let allowed = personal && ATTrackingManager.trackingAuthorizationStatus == .authorized
        LPMPrivacySettings.setGDPRConsent(allowed)
        // "Do not sell or share my data", for the privacy laws of the states of the US.
        LPMPrivacySettings.setCCPA(!allowed)
        // The game is for 13 and over (docs/store/listing.md).
        LPMPrivacySettings.setCOPPA(false)
    }

    private func makeAds(_ rewardedId: String, _ interstitialId: String) {
        let rewarded = LPMRewardedAd(adUnitId: rewardedId)
        rewarded.setDelegate(rewardedEars)
        self.rewarded = rewarded
        let interstitial = LPMInterstitialAd(adUnitId: interstitialId)
        interstitial.setDelegate(interstitialEars)
        self.interstitial = interstitial
    }

    private func tell(_ kind: String, _ what: String) {
        notifyListeners("ad", data: ["kind": kind, "what": what])
    }
}

private final class RewardedEars: NSObject, LPMRewardedAdDelegate {
    private let tell: (String) -> Void
    init(_ tell: @escaping (String) -> Void) { self.tell = tell }

    func didLoadAd(with adInfo: LPMAdInfo) { tell("loaded") }
    func didFailToLoadAd(withAdUnitId adUnitId: String, error: Error) { tell("loadFailed") }
    func didDisplayAd(with adInfo: LPMAdInfo) { tell("shown") }
    func didFailToDisplayAd(with adInfo: LPMAdInfo, error: Error) { tell("showFailed") }
    func didRewardAd(with adInfo: LPMAdInfo, reward: LPMReward) { tell("rewarded") }
    func didCloseAd(with adInfo: LPMAdInfo) { tell("closed") }
}

private final class InterstitialEars: NSObject, LPMInterstitialAdDelegate {
    private let tell: (String) -> Void
    init(_ tell: @escaping (String) -> Void) { self.tell = tell }

    func didLoadAd(with adInfo: LPMAdInfo) { tell("loaded") }
    func didFailToLoadAd(withAdUnitId adUnitId: String, error: Error) { tell("loadFailed") }
    func didDisplayAd(with adInfo: LPMAdInfo) { tell("shown") }
    func didFailToDisplayAd(with adInfo: LPMAdInfo, error: Error) { tell("showFailed") }
    func didCloseAd(with adInfo: LPMAdInfo) { tell("closed") }
}
