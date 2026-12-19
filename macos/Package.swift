// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "NetTrafficMonitor",
    platforms: [
        .macOS(.v13)
    ],
    products: [
        .executable(name: "NetTrafficMonitor", targets: ["NetTrafficMonitor"])
    ],
    targets: [
        .executableTarget(
            name: "NetTrafficMonitor",
            path: "Sources/NetTrafficMonitor"
        )
    ]
)
