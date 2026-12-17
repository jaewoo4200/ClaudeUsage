import AppKit
import QuartzCore
import SwiftUI
import XCTest
@testable import ClaudeUsage

final class MimoAnimationTests: XCTestCase {
    @MainActor
    func testLayerArtworkMatchesAllThemesAndMoodsAndMovesInsideFixedBounds() throws {
        var comparisons: [NSImage] = []
        for theme in ThemeKind.allCases {
            for mood in PetMood.allCases {
                let view = MimoLayerView()
                view.configure(configuration(theme: theme, mood: mood))
                let originalBounds = view.bounds
                let first = try bitmap(view)
                view.applyPose(time: 0.46)
                let second = try bitmap(view)
                XCTAssertEqual(view.bounds, originalBounds)
                XCTAssertNotEqual(first.tiffRepresentation, second.tiffRepresentation, "\(theme) \(mood) must move")
                XCTAssertTrue(view.parts.values.allSatisfy { $0.contents != nil })
                let reference = MimoCharacter(mood: mood, pressure: 58, theme: theme, tokens: theme.tokens,
                                              stateColor: .orange, size: 96, time: 0)
                let originalRenderer = ImageRenderer(content: reference.background(Color.white))
                originalRenderer.scale = 2
                let originalPixels = try pixels(XCTUnwrap(originalRenderer.cgImage))
                let layerPixels = try pixels(XCTUnwrap(first.cgImage(forProposedRect: nil, context: nil, hints: nil)))
                let difference = zip(originalPixels, layerPixels).reduce(0.0) { $0 + abs(Double($1.0) - Double($1.1)) }
                    / Double(originalPixels.count * 255)
                XCTAssertLessThan(difference, 0.025, "\(theme) \(mood) artwork drifted")
                let renderer = ImageRenderer(content: HStack(spacing: 0) {
                    reference
                    Image(nsImage: first).resizable().frame(width: 96, height: 96)
                    Image(nsImage: second).resizable().frame(width: 96, height: 96)
                }.padding(8).background(Color.white))
                renderer.scale = 2
                comparisons.append(try XCTUnwrap(renderer.nsImage))
            }
        }
        let sheet = ImageRenderer(content: VStack(spacing: 0) {
            ForEach(0..<6, id: \.self) { row in
                HStack(spacing: 0) {
                    ForEach(0..<6, id: \.self) { column in
                        Image(nsImage: comparisons[row * 6 + column]).resizable()
                            .frame(width: 304, height: 112)
                    }
                }
            }
        })
        sheet.scale = 1
        let image = try XCTUnwrap(sheet.cgImage)
        let png = try XCTUnwrap(NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]))
        XCTAssertGreaterThan(png.count, 20_000)
        try png.write(to: URL(fileURLWithPath: "/private/tmp/ClaudeUsage-mimo-layer-comparison.png"))
    }

    @MainActor
    func testUnchangedUpdatesReuseArtworkAndThemeChangesInvalidateIt() {
        let view = MimoLayerView()
        let config = configuration()
        view.configure(config)
        let arm = view.parts[.leftArm]
        for _ in 0..<60 { view.configure(config) }
        XCTAssertEqual(view.artworkRevision, 1)
        XCTAssertTrue(arm === view.parts[.leftArm])
        view.configure(configuration(theme: .toss))
        XCTAssertEqual(view.artworkRevision, 2)
        XCTAssertFalse(arm === view.parts[.leftArm])
        XCTAssertNil(view.hitTest(.init(x: 48, y: 48)), "The character must not intercept widget dragging")
    }

    @MainActor
    func testVisibleLayersAnimateAndDetachingStopsThem() async throws {
        let view = MimoLayerView()
        view.configure(configuration())
        let window = NSWindow(contentRect: CGRect(x: 80, y: 80, width: 96, height: 96),
                              styleMask: [.borderless], backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        defer { window.close() }
        window.contentView = view
        window.orderFrontRegardless()
        try await Task.sleep(nanoseconds: 150_000_000)
        let hand = try XCTUnwrap(view.parts[.leftHand])
        let first = try XCTUnwrap(hand.presentation()).transform.m42
        try await Task.sleep(nanoseconds: 250_000_000)
        let second = try XCTUnwrap(hand.presentation()).transform.m42
        XCTAssertNotEqual(first, second, accuracy: 0.001)
        XCTAssertNotNil(view.parts[.eyes]?.animation(forKey: "transform.scale.y"))
        XCTAssertNotNil(view.parts[.leftArm]?.animation(forKey: "transform.rotation.z"))
        XCTAssertNil(view.parts[.shell]?.animationKeys())
        let animation = try XCTUnwrap(hand.animation(forKey: "transform.translation.y"))
        XCTAssertEqual(animation.preferredFrameRateRange.preferred, 24)
        let revision = view.artworkRevision
        view.setAnimationActive(false)
        XCTAssertTrue(view.parts.values.allSatisfy { ($0.animationKeys() ?? []).isEmpty })
        view.setAnimationActive(true)
        XCTAssertNotNil(hand.animation(forKey: "transform.translation.y"))
        XCTAssertEqual(view.artworkRevision, revision, "Visibility changes must reuse textures")
        window.contentView = nil
        XCTAssertTrue(view.parts.values.allSatisfy { ($0.animationKeys() ?? []).isEmpty })
        window.contentView = view
        XCTAssertNotNil(hand.animation(forKey: "transform.translation.y"))
        view.configure(configuration(mode: .still))
        XCTAssertTrue(view.parts.values.allSatisfy { ($0.animationKeys() ?? []).isEmpty })
        view.configure(configuration(mode: .lively))
        XCTAssertEqual(view.parts[.leftHand]?.animation(forKey: "transform.translation.y")?
            .preferredFrameRateRange.preferred, 30)
        MimoLayerCharacter.dismantleNSView(view, coordinator: ())
        XCTAssertTrue(view.parts.values.allSatisfy { ($0.animationKeys() ?? []).isEmpty })
    }

    @MainActor
    private func configuration(theme: ThemeKind = .aura, mood: PetMood = .focused,
                               mode: MimoAnimationMode = .automatic) -> MimoLayerView.Configuration {
        .init(mood: mood, pressure: 58, theme: theme, stateColor: .orange, size: 96,
              mode: mode, colorScheme: .light, scale: 2)
    }

    @MainActor
    private func pixels(_ image: CGImage) throws -> [UInt8] {
        let context = try XCTUnwrap(CGContext(data: nil, width: 192, height: 192, bitsPerComponent: 8,
                                             bytesPerRow: 192 * 4, space: CGColorSpaceCreateDeviceRGB(),
                                             bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
        context.draw(image, in: CGRect(x: 0, y: 0, width: 192, height: 192))
        let data = try XCTUnwrap(context.data).assumingMemoryBound(to: UInt8.self)
        return Array(UnsafeBufferPointer(start: data, count: 192 * 192 * 4))
    }

    @MainActor
    private func bitmap(_ view: MimoLayerView) throws -> NSImage {
        let context = try XCTUnwrap(CGContext(data: nil, width: 192, height: 192,
                                             bitsPerComponent: 8, bytesPerRow: 192 * 4,
                                             space: CGColorSpaceCreateDeviceRGB(),
                                             bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
        context.setFillColor(NSColor.white.cgColor)
        context.fill(CGRect(x: 0, y: 0, width: 192, height: 192))
        context.translateBy(x: 0, y: 192)
        context.scaleBy(x: 2, y: -2)
        try XCTUnwrap(view.layer).render(in: context)
        return NSImage(cgImage: try XCTUnwrap(context.makeImage()), size: NSSize(width: 96, height: 96))
    }
}
