// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "SwervefcLevelplay",
    platforms: [.iOS(.v16)],
    products: [
        .library(name: "SwervefcLevelplay", targets: ["LevelPlayPlugin"])
    ],
    dependencies: [
        .package(name: "capacitor-ios", path: "../../ios/App/CapApp-SPM/symlinks/capacitor-ios"),
        // LevelPlay, and Unity Ads as the network behind it. Keep in step with android/build.gradle.
        .package(url: "https://github.com/ironsource-mobile/LevelPlay-Swift-Package", exact: "9.8.0"),
        .package(url: "https://github.com/ironsource-mobile/LevelPlay-UnityAds-Adapter-Swift-Package", exact: "5.14.0")
    ],
    targets: [
        .target(
            name: "LevelPlayPlugin",
            dependencies: [
                .product(name: "Capacitor", package: "capacitor-ios"),
                .product(name: "UnityMediationSDK", package: "LevelPlay-Swift-Package"),
                .product(name: "UnityAdsAdapter", package: "LevelPlay-UnityAds-Adapter-Swift-Package")
            ],
            path: "ios/Sources/LevelPlayPlugin")
    ]
)
