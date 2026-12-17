import AppKit
import QuartzCore
import SwiftUI

struct MimoLayerCharacter: NSViewRepresentable {
    let mood: PetMood
    let pressure: Double
    let theme: ThemeKind
    let stateColor: Color
    let size: CGFloat
    let mode: MimoAnimationMode
    var active = true
    @Environment(\.colorScheme) private var colorScheme
    @Environment(\.displayScale) private var displayScale

    func makeNSView(context: Context) -> MimoLayerView { MimoLayerView() }

    func updateNSView(_ view: MimoLayerView, context: Context) {
        view.setAnimationActive(active)
        view.configure(.init(mood: mood, pressure: pressure, theme: theme, stateColor: stateColor,
                             size: size, mode: mode, colorScheme: colorScheme, scale: displayScale))
    }

    static func dismantleNSView(_ view: MimoLayerView, coordinator: ()) { view.stopAnimations() }
}

/// Reuses the SwiftUI artwork as textures. Core Animation moves the parts without a per-frame view update.
@MainActor
final class MimoLayerView: NSView {
    struct Configuration: Equatable {
        let mood: PetMood
        let pressure: Double
        let theme: ThemeKind
        let stateColor: Color
        let size: CGFloat
        let mode: MimoAnimationMode
        let colorScheme: ColorScheme
        let scale: CGFloat
    }

    enum Part: String {
        case shell, leftArm, rightArm, leftLeg, rightLeg, eyes, mouth, laptop, leftHand, rightHand, light, mark
    }

    private(set) var configuration: Configuration?
    private(set) var parts: [Part: CALayer] = [:]
    private(set) var artworkRevision = 0
    private var animationActive = true
    override var isFlipped: Bool { true }
    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    override init(frame: NSRect) {
        super.init(frame: frame)
        wantsLayer = true
        layer?.isGeometryFlipped = true
    }

    convenience init() { self.init(frame: .zero) }
    required init?(coder: NSCoder) { nil }

    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        if window == nil { stopAnimations() } else { startAnimations() }
    }

    func configure(_ value: Configuration) {
        guard value != configuration else { return }
        configuration = value
        artworkRevision += 1
        stopAnimations()
        layer?.sublayers?.forEach { $0.removeFromSuperlayer() }
        parts.removeAll()
        frame.size = NSSize(width: value.size, height: value.size)
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        makeArtwork(value)
        applyPose(time: 0)
        CATransaction.commit()
        if window != nil { startAnimations() }
    }

    private func makeArtwork(_ c: Configuration) {
        let s = c.size
        let tokens = c.theme.tokens
        let levelColor = tokens.color(forLevel: UsageLevel.from(c.pressure))
        add(.leftLeg, MimoLeg(size: s, color: levelColor, angle: 0, footDirection: -1),
            x: -0.12, y: 0.28 - 0.23 / 2, topAnchor: true)
        add(.rightLeg, MimoLeg(size: s, color: tokens.accentSecondary, angle: 0, footDirection: 1),
            x: 0.12, y: 0.28 - 0.23 / 2, topAnchor: true)
        add(.leftArm, MimoArm(size: s, color: levelColor, angle: 0),
            x: -0.27, y: 0.035 - 0.30 / 2, topAnchor: true)
        add(.rightArm, MimoArm(size: s, color: tokens.accentSecondary, angle: 0),
            x: 0.27, y: 0.035 - 0.30 / 2, topAnchor: true)
        add(.shell, MimoShell(theme: c.theme, size: s, levelColor: levelColor))
        let expression = MimoExpression(mood: c.mood, color: c.stateColor, size: s, eyeShift: 0, blinkScale: 1)
        add(.eyes, expression.eyes)
        add(.mouth, expression.mouth)
        if let eyes = parts[.eyes], let mouth = parts[.mouth] {
            let padding = s * 0.04
            let eyeHeight = eyes.bounds.height - padding * 2
            let mouthHeight = mouth.bounds.height - padding * 2
            let height = eyeHeight + max(1, s * 0.025) + mouthHeight
            eyes.position.y = s * 0.43 + (-height + eyeHeight) / 2
            mouth.position.y = s * 0.43 + (height - mouthHeight) / 2
        }
        if c.mood == .focused {
            let laptop = MimoLaptop(size: s, leftHandColor: levelColor, rightHandColor: tokens.accentSecondary,
                                   screenAccent: c.stateColor, time: 0, showsHands: false)
            add(.laptop, laptop)
            add(.leftHand, laptop.hand(color: levelColor), x: -0.16, y: 0.015)
            add(.rightHand, laptop.hand(color: tokens.accentSecondary), x: 0.16, y: 0.015)
        } else {
            add(.light, Circle().fill(Color.white.opacity(0.92))
                .frame(width: s * 0.075, height: s * 0.075)
                .overlay(Circle().trim(from: 0, to: max(0.08, min(1, c.pressure / 100)))
                    .stroke(c.stateColor, lineWidth: max(1, s * 0.022)).rotationEffect(.degrees(-90))), y: 0.205)
        }
        if c.mood != .waiting && c.mood != .calm {
            add(.mark, MimoActionMark(mood: c.mood, color: c.stateColor, size: s, time: .pi / 3.2)
                .frame(width: s, height: s))
        }
    }

    private func add<V: View>(_ part: Part, _ artwork: V, x: CGFloat = 0, y: CGFloat = 0, topAnchor: Bool = false) {
        guard let c = configuration else { return }
        // Padding keeps the rotated eyes, feet, strokes and laptop shadow inside their textures.
        let padding = c.size * 0.04
        let renderer = ImageRenderer(content: artwork.padding(padding)
            .environment(\.colorScheme, c.colorScheme).environment(\.displayScale, c.scale))
        renderer.scale = max(1, c.scale)
        guard let image = renderer.cgImage else { return }
        let sprite = CALayer()
        sprite.name = part.rawValue
        sprite.contents = image
        sprite.contentsScale = renderer.scale
        sprite.bounds = CGRect(x: 0, y: 0, width: CGFloat(image.width) / renderer.scale,
                               height: CGFloat(image.height) / renderer.scale)
        sprite.anchorPoint = CGPoint(x: 0.5, y: topAnchor ? padding / sprite.bounds.height : 0.5)
        sprite.position = CGPoint(x: c.size * (0.5 + x), y: c.size * (0.5 + y))
        parts[part] = sprite
        layer?.addSublayer(sprite)
    }

    func applyPose(time: TimeInterval) {
        guard let c = configuration else { return }
        let pose = MimoPose.resolve(mood: c.mood, time: time)
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        for (part, angle) in [(Part.leftArm, pose.leftArm), (.rightArm, pose.rightArm),
                              (.leftLeg, pose.leftLeg), (.rightLeg, pose.rightLeg)] {
            parts[part]?.setValue(angle * .pi / 180, forKeyPath: "transform.rotation.z")
        }
        parts[.eyes]?.setValue(pose.eyeShift * c.size, forKeyPath: "transform.translation.x")
        parts[.eyes]?.setValue(pose.blinkScale, forKeyPath: "transform.scale.y")
        parts[.light]?.setValue(pose.statusPulse, forKeyPath: "transform.scale")
        parts[.leftHand]?.setValue(sin(time * 7.2) * c.size * 0.012, forKeyPath: "transform.translation.y")
        parts[.rightHand]?.setValue(sin(time * 7.2 + .pi) * c.size * 0.012, forKeyPath: "transform.translation.y")
        parts[.mark]?.opacity = Float((0.55 + abs(sin(time * 1.6)) * 0.35) / 0.9)
        CATransaction.commit()
    }

    func stopAnimations() { parts.values.forEach { $0.removeAllAnimations() } }

    func setAnimationActive(_ active: Bool) {
        guard animationActive != active else { return }
        animationActive = active
        if active, window != nil { startAnimations() } else { stopAnimations() }
    }

    private func startAnimations() {
        guard animationActive, let c = configuration, c.mode != .still else { return }
        stopAnimations()
        let mood = c.mood
        func rotation(_ part: Part, frequency: Double, _ angle: (MimoPose) -> Double) {
            animate(part, key: "transform.rotation.z", frequency: frequency) {
                angle(MimoPose.resolve(mood: mood, time: $0)) * .pi / 180
            }
        }
        rotation(.leftArm, frequency: mood == .focused ? 3.4 : 1.35) { $0.leftArm }
        rotation(.rightArm, frequency: mood == .focused || mood == .refreshed ? 3.4 : 1.35) { $0.rightArm }
        rotation(.leftLeg, frequency: mood == .calm ? 1.35 : 3.4) { $0.leftLeg }
        rotation(.rightLeg, frequency: mood == .calm ? 1.35 : 3.4) { $0.rightLeg }
        animate(.eyes, key: "transform.translation.x", frequency: mood == .focused ? 3.4 : 0.85) {
            Double(MimoPose.resolve(mood: mood, time: $0).eyeShift * c.size)
        }
        if mood != .sleepy && mood != .tired {
            let blink = CAKeyframeAnimation(keyPath: "transform.scale.y")
            let closed = mood == .focused ? 0.7 : 0.16
            blink.values = [1, 1, closed, closed, 1]
            blink.keyTimes = [0, 0.93, 0.95, 0.98, 1]
            blink.duration = 4.4
            install(blink, on: .eyes)
        }
        animate(.light, key: "transform.scale", frequency: 1.7) {
            Double(MimoPose.resolve(mood: mood, time: $0).statusPulse)
        }
        animate(.leftHand, key: "transform.translation.y", frequency: 7.2) { sin($0 * 7.2) * c.size * 0.012 }
        animate(.rightHand, key: "transform.translation.y", frequency: 7.2) { sin($0 * 7.2 + .pi) * c.size * 0.012 }
        animate(.mark, key: "opacity", frequency: 1.6) { (0.55 + abs(sin($0 * 1.6)) * 0.35) / 0.9 }
    }

    private func animate(_ part: Part, key: String, frequency: Double, value: (Double) -> Double) {
        guard parts[part] != nil else { return }
        let duration = 2 * Double.pi / frequency
        let values = (0...64).map { value(Double($0) / 64 * duration) }
        guard let low = values.min(), let high = values.max(), high - low > 0.0001 else { return }
        let animation = CAKeyframeAnimation(keyPath: key)
        animation.values = values
        animation.duration = duration
        install(animation, on: part)
    }

    private func install(_ animation: CAKeyframeAnimation, on part: Part) {
        animation.repeatCount = .infinity
        animation.calculationMode = .linear
        let fps: Float = configuration?.mode == .lively ? 30 : 24
        animation.preferredFrameRateRange = CAFrameRateRange(minimum: 12, maximum: fps, preferred: fps)
        parts[part]?.add(animation, forKey: animation.keyPath)
    }
}
