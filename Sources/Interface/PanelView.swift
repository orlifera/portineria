import ServiceManagement
import SwiftUI

struct PanelView: View {
    @State private var login = SMAppService.mainApp.status == .enabled
    private var engine: Engine { .shared }
    private func bind(_ k: WritableKeyPath<AppState, Bool>) -> Binding<Bool> { Binding(get: { store.state[keyPath: k] }, set: { v in store.update { $0[keyPath: k] = v } }) }
    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(alignment: .firstTextBaseline) {
                Text("Portineria").font(.system(size: 20, weight: .semibold)); Spacer()
                Text(engine.servers.isEmpty ? "Nobody in" : engine.servers.count == 1 ? "1 server" : "\(engine.servers.count) servers").foregroundStyle(.secondary)
            }.padding(EdgeInsets(top: 18, leading: 20, bottom: 12, trailing: 20))
            Divider()
            list.frame(height: engine.frozen).frame(maxHeight: 420).fixedSize(horizontal: false, vertical: true).onGeometryChange(for: CGFloat.self) { $0.size.height } action: { engine.height = $0 }
            Divider()
            VStack(alignment: .leading, spacing: 10) {
                Toggle("Show the number in the menu bar", isOn: bind(\.count))
                HStack {
                    Toggle("Open at login", isOn: Binding(get: { login }, set: { on in
                        guard customData == nil else { return }
                        try? on ? SMAppService.mainApp.register() : SMAppService.mainApp.unregister(); login = SMAppService.mainApp.status == .enabled
                    })); Spacer(); Button("Quit") { NSApp.terminate(nil) }
                }
            }.toggleStyle(.checkbox).padding(EdgeInsets(top: 14, leading: 20, bottom: 16, trailing: 20))
        }.frame(width: 390).onHover { if !$0 { engine.arrange() } }
    }
    private var list: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 2) {
                if engine.rows.isEmpty { Text("No dev server is running. Start one and it shows up here.").foregroundStyle(.secondary).frame(maxWidth: .infinity, alignment: .leading).padding(.vertical, 14).padding(.horizontal, 10) }
                ForEach(engine.rows) { Row(entry: $0.entry, gone: $0.gone) }
                if !engine.ports.isEmpty {
                    Button { engine.unfreeze(); store.update { $0.others.toggle() } } label: {
                        HStack(spacing: 6) { Image(systemName: "chevron.right").font(.system(size: 10, weight: .bold)).rotationEffect(.degrees(store.state.others ? 90 : 0)); Text("Other ports in use"); Spacer(); Text("\(engine.ports.count)").monospacedDigit() }
                            .foregroundStyle(.secondary).padding(.horizontal, 10).padding(.vertical, 8).contentShape(.rect)
                    }.buttonStyle(.plain).accessibilityValue(store.state.others ? "Shown" : "Hidden")
                    if store.state.others { ForEach(engine.ports) { e in
                        HStack { Text(verbatim: "\(e.port)").monospacedDigit().frame(width: 52, alignment: .leading); Text(e.program).lineLimit(1); Spacer(); if [5000, 7000].contains(e.port), e.program == "ControlCenter" { Text("AirPlay Receiver").foregroundStyle(.secondary) } }
                            .font(.callout).padding(.horizontal, 10).padding(.vertical, 3).accessibilityElement(children: .combine)
                    } }
                }
                ForEach(engine.late) { Row(entry: $0.entry, gone: $0.gone) }
            }.padding(10)
        }.scrollBounceBehavior(.basedOnSize)
    }
}
private struct Row: View {
    let entry: Entry, gone: Bool
    var body: some View {
        let p = entry.project!, e = Engine.shared, name = p.name
        HStack(spacing: 10) {
            VStack(alignment: .leading, spacing: 2) {
                Text(name).font(.system(size: 14, weight: .semibold)).foregroundStyle(gone ? .secondary : .primary).lineLimit(1).truncationMode(.middle)
                HStack(spacing: 5) {
                    Text(verbatim: ":\(entry.port)").monospacedDigit().foregroundStyle(gone ? .secondary : .primary)
                    if !gone { Text([entry.kind, Ports.age(Date.now.timeIntervalSince1970 - entry.started)].compactMap { $0 }.joined(separator: ", ")).lineLimit(1) }
                    if entry.everywhere, !gone { Image(systemName: "wifi").help("Listens on your network too, not only on this Mac").accessibilityLabel("Listens on your network too") }
                }.font(.callout).foregroundStyle(.secondary)
            }
            Spacer(minLength: 8)
            if gone { Text("Stopped").foregroundStyle(.secondary) } else if e.stopping.contains(entry.mark) { ProgressView().controlSize(.small).accessibilityLabel("Stopping \(name)") } else {
                Button("Open") { if e.rested { NSWorkspace.shared.open(entry.address) } }.accessibilityLabel(Text(verbatim: "Open \(name), port \(entry.port)"))
                let hard = e.stubborn.contains(entry.mark)
                Button(hard ? "Force stop" : "Stop") { e.stop(entry) }.tint(hard ? .red : nil).help(hard ? "It ignored the first request. Unsaved work in it is lost." : "Like ⌃C in the terminal").accessibilityLabel(Text(verbatim: "\(hard ? "Force stop" : "Stop") \(name), port \(entry.port)"))
            }
        }
        .padding(.horizontal, 10).padding(.vertical, 8).contentShape(.rect)
        .contextMenu {
            Button("Copy address") { NSPasteboard.general.clearContents(); NSPasteboard.general.setString(entry.address.absoluteString, forType: .string) }
            Button("Show folder in Finder") { NSWorkspace.shared.activateFileViewerSelecting([URL(fileURLWithPath: p.path)]) }
        }
    }
}
