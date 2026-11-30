import SwiftUI
import Combine

enum AppLanguage: String, CaseIterable, Codable, Identifiable {
    case ko, en
    var id: String { rawValue }
    var displayName: String {
        switch self {
        case .ko: return "한국어"
        case .en: return "English"
        }
    }
}

@MainActor
final class LanguageStore: ObservableObject {
    static let shared = LanguageStore()
    private let key = "appLanguage"

    @Published var current: AppLanguage {
        didSet { UserDefaults.standard.set(current.rawValue, forKey: key) }
    }

    init() {
        if let raw = UserDefaults.standard.string(forKey: "appLanguage"),
           let lang = AppLanguage(rawValue: raw) {
            self.current = lang
        } else {
            // 시스템 locale에 따라 첫 설정
            let lang = Locale.current.language.languageCode?.identifier ?? "ko"
            self.current = lang.hasPrefix("ko") ? .ko : .en
        }
    }
}

// String을 key로 보고 dictionary lookup
extension String {
    @MainActor
    var l: String {
        L10n.t(self)
    }
}

enum L10n {
    @MainActor
    static func t(_ key: String) -> String {
        let lang = LanguageStore.shared.current
        return strings[key]?[lang] ?? key
    }

    static let strings: [String: [AppLanguage: String]] = [
        "gemini_connect": [.ko: "Gemini 연결", .en: "Connect Gemini"],
        "gemini_web_subscription": [.ko: "Gemini 웹·앱 구독", .en: "Gemini Apps subscription"],
        "gemini_open_browser": [.ko: "브라우저에서 열기", .en: "Open in browser"],
        "gemini_connection_help": [.ko: "연결 도움말", .en: "Connection help"],
        "gemini_cookie_header": [.ko: "Gemini 요청의 Cookie 헤더", .en: "Cookie header from a Gemini request"],
        "gemini_account_index": [.ko: "Google 계정 번호: %d", .en: "Google account index: %d"],
        "gemini_session_consent": [.ko: "Google 로그인 세션을 이 Mac의 키체인에 저장하고 Gemini 사용량 조회에 사용하는 데 동의합니다. 공식 외부 API가 아니며 연결이 만료될 수 있습니다.", .en: "Allow this Google session to be stored in this Mac's Keychain for Gemini usage checks. This is not a supported public API and the connection may expire."],
        "gemini_disconnect": [.ko: "연결 해제", .en: "Disconnect"],
        "gemini_verify_connect": [.ko: "확인 후 연결", .en: "Verify and connect"],
        "gemini_connected": [.ko: "연결되었습니다. 실제 구독 한도를 조회했습니다.", .en: "Connected. Subscription limits were fetched successfully."],
        "gemini_invalid_cookie": [.ko: "유효한 Gemini 로그인 Cookie 헤더와 계정 번호가 필요합니다.", .en: "Enter a valid Gemini session Cookie header and account index."],
        "gemini_session_expired": [.ko: "Gemini 로그인이 만료되었거나 계정이 일치하지 않습니다. 브라우저에서 다시 로그인한 뒤 연결해 주세요.", .en: "The Gemini session expired or the account does not match. Sign in in your browser and reconnect."],
        "gemini_reconnecting": [.ko: "자동 재연결 중", .en: "Reconnecting automatically"],
        "gemini_connection_status": [.ko: "Gemini 연결 상태", .en: "Gemini connection status"],
        "gemini_stale": [.ko: "최근 조회 실패 · 이전 사용량", .en: "Refresh failed · Previous usage"],
        "gemini_last_updated": [.ko: "마지막 조회: %@", .en: "Last updated: %@"],
        "gemini_refresh_interrupted": [.ko: "조회가 중단되었습니다. 다음 조회에서 다시 확인합니다.", .en: "Refresh was interrupted. Checking again on the next refresh."],
        "gemini_reconnect_needs_action": [.ko: "Gemini 자동 재연결을 완료하지 못했습니다. 브라우저 로그인과 접근 권한을 확인한 뒤 연결해 주세요. 자동 시도는 15분 후 다시 가능합니다.", .en: "Gemini could not reconnect automatically. Check browser sign-in and access permissions, then reconnect. Automatic retries wait 15 minutes."],
        "gemini_reconnect_consent": [.ko: "세션이 만료되면 선택한 브라우저·프로필의 로그인 세션을 자동으로 다시 읽어 Gemini에 연결하는 데 동의합니다. (선택)", .en: "Allow automatically rereading this browser profile's session to reconnect Gemini when the saved session expires. (Optional)"],
        "gemini_reconnect_scope": [.ko: "이 프로필의 선택한 Google 계정 번호만 사용합니다. 다른 프로필을 찾거나 권한 창을 자동 승인하지 않습니다. 브라우저의 로그인 계정·순서를 바꾸면 다시 연결해 주세요. 언제든 자동 재연결을 끌 수 있습니다.", .en: "Uses only the selected Google account number in this profile, without searching other profiles or approving permission prompts. Reconnect if browser accounts or their order change. You can revoke this permission at any time."],
        "gemini_reconnect_source": [.ko: "자동 재연결: %@ · 계정 %d", .en: "Auto-reconnect: %@ · account %d"],
        "gemini_reconnect_disable": [.ko: "자동 재연결 끄기", .en: "Turn off automatic reconnection"],
        "gemini_reconnect_disabled": [.ko: "자동 재연결 동의를 철회했습니다. 현재 저장된 세션은 그대로 사용합니다.", .en: "Automatic reconnection permission was revoked. The current saved session is still used."],
        "gemini_recovery_attempt": [.ko: "최근 자동 연결 시도: %@ · %@", .en: "Last automatic connection attempt: %@ · %@"],
        "gemini_refresh_failure": [.ko: "최근 조회 실패 시작: %@\n%@", .en: "Latest refresh failure began: %@\n%@"],
        "gemini_stored_session_missing": [.ko: "자동 재연결 설정은 있지만 저장된 Gemini 세션을 찾지 못했습니다. 프로필의 연결 권한을 다시 확인하려면 직접 연결해 주세요.", .en: "Automatic reconnection is configured, but the saved Gemini session is missing. Connect manually to verify authorization for this profile again."],
        "gemini_keychain_read_error": [.ko: "저장된 Gemini 세션을 키체인에서 읽지 못했습니다. 연결은 삭제하지 않았으며 다음 조회 때 다시 시도합니다. 잠금 또는 접근 권한을 확인해 주세요.", .en: "Could not read the saved Gemini session from Keychain. The connection was not removed and will be retried on the next poll. Check Keychain lock and access permissions."],
        "gemini_recovery_started": [.ko: "완료 결과 없음", .en: "No completion recorded"],
        "gemini_recovery_succeeded": [.ko: "연결 성공", .en: "Connected"],
        "gemini_recovery_accessDenied": [.ko: "브라우저 세션 접근 권한 필요", .en: "Browser session access permission needed"],
        "gemini_recovery_noSession": [.ko: "선택한 프로필에 로그인 세션 없음", .en: "No signed-in session in the selected profile"],
        "gemini_recovery_readFailed": [.ko: "브라우저 세션을 읽지 못함", .en: "Could not read the browser session"],
        "gemini_recovery_timedOut": [.ko: "브라우저 읽기 시간 초과", .en: "Browser read timed out"],
        "gemini_recovery_readerBusy": [.ko: "이전 브라우저 읽기가 아직 종료되지 않음", .en: "Previous browser read has not finished"],
        "gemini_recovery_authRejected": [.ko: "다시 읽은 세션도 인증 거절됨", .en: "Imported session also rejected as unauthenticated"],
        "gemini_recovery_requestRejected": [.ko: "Gemini가 조회 요청을 거절함", .en: "Gemini rejected the usage request"],
        "gemini_recovery_responseChanged": [.ko: "사용량 응답 형식을 확인할 수 없음", .en: "Unrecognized usage response"],
        "gemini_recovery_noLimits": [.ko: "사용량 한도 정보 없음", .en: "No usage limits returned"],
        "gemini_recovery_network": [.ko: "네트워크 조회 실패", .en: "Network request failed"],
        "gemini_recovery_rateLimited": [.ko: "조회 횟수 제한", .en: "Too many requests"],
        "gemini_recovery_keychain": [.ko: "갱신한 세션을 키체인에 저장하지 못함", .en: "Could not save the renewed session in Keychain"],
        "gemini_recovery_cancelled": [.ko: "시도 중단됨", .en: "Attempt interrupted"],
        "gemini_request_rejected": [.ko: "Gemini가 조회 요청을 거부하거나 다른 주소로 보냈습니다. 선택한 프로필·계정 번호를 확인해 주세요. 로그인 만료로 단정할 수는 없습니다.", .en: "Gemini rejected or redirected the usage request. Check the selected profile and account number; this does not necessarily mean your login expired."],
        "gemini_response_changed": [.ko: "Gemini 사용량 응답을 해석하지 못했습니다. 잠시 후 다시 시도하고, 계속되면 앱 업데이트를 확인해 주세요.", .en: "Could not read the Gemini usage response. Try again shortly; if this persists, check for an app update."],
        "gemini_no_limits": [.ko: "이 계정에서 Gemini 웹·앱 구독 한도를 제공하지 않습니다.", .en: "This account does not report Gemini Apps subscription limits."],
        "gemini_rate_limited": [.ko: "Google이 조회를 잠시 제한했습니다. 5분 후 다시 확인합니다.", .en: "Google temporarily limited requests. Retrying in five minutes."],
        "gemini_network_error": [.ko: "Gemini 사용량을 가져오지 못했습니다. 연결 상태를 확인해 주세요.", .en: "Could not fetch Gemini usage. Check your connection."],
        "gemini_tokens_not_reported": [.ko: "Google은 이 조회에서 토큰 수를 제공하지 않습니다. 오늘 토큰 합계는 Claude·Codex만 포함합니다.", .en: "Google does not report token counts here. Today's token total includes Claude and Codex only."],
        "gemini_keychain_remove_error": [.ko: "키체인에서 Gemini 세션을 삭제하지 못했습니다. 조회는 중지했습니다. 키체인 접근 권한을 확인한 뒤 다시 연결 해제를 눌러 주세요.", .en: "Could not remove the Gemini session from Keychain. Polling has stopped. Check Keychain permissions and try disconnecting again."],
        // ==== 메뉴바 라벨 ====
        "login": [.ko: "로그인", .en: "Sign in"],

        // ==== 드롭다운 헤더 ====
        "claude_usage": [.ko: "Claude 사용량", .en: "Claude Usage"],
        "openai_usage": [.ko: "Codex 사용량", .en: "Codex Usage"],
        "logged_in": [.ko: "로그인됨", .en: "Signed in"],
        "connected_automatically": [.ko: "자동 연결됨", .en: "Connected automatically"],

        // ==== 사용량 카드 ====
        "five_hour": [.ko: "5시간", .en: "5-hour"],
        "seven_day": [.ko: "7일", .en: "7-day"],
        "claude_design": [.ko: "Claude Design", .en: "Claude Design"],
        "claude_fable": [.ko: "Claude Fable", .en: "Claude Fable"],
        "breakdown_title": [.ko: "주간 사용 내역", .en: "Weekly breakdown"],
        "breakdown_claude_title": [.ko: "Claude · 주간 사용 내역", .en: "Claude · weekly breakdown"],
        "breakdown_share": [.ko: "주간 사용량의 서비스별 비율", .en: "Weekly usage by service"],
        "breakdown_chats": [.ko: "채팅", .en: "Chats"],
        "breakdown_other": [.ko: "기타", .en: "Other"],
        "breakdown_as_of": [.ko: "집계 시각", .en: "As of"],
        "breakdown_toggle": [.ko: "구성", .en: "Mix"],
        "breakdown_toggle_help": [.ko: "주간 사용 구성 보기", .en: "Show weekly usage mix"],
        "widget_breakdown_pin": [.ko: "위젯의 주간 구성 펼침 고정", .en: "Keep the widget usage mix expanded"],
        "widget_breakdown_unpin": [.ko: "주간 구성 고정 해제", .en: "Unpin the widget usage mix"],
        "breakdown_of_week": [.ko: "7일 사용분 %d%%의 구성", .en: "Mix of %d%% weekly usage"],
        "breakdown_explanation": [.ko: "Claude의 주간 사용량을 서비스별로 나눈 비율입니다. 별도 한도가 아니며 Mimo의 최고 사용률에 포함되지 않습니다.", .en: "The service mix of your consumed Claude weekly usage. These shares are not separate limits and do not affect Mimo's peak usage."],

        // ==== Companion ====
        "section_companion": [.ko: "펫", .en: "Companion"],
        "pet_enabled_desc": [.ko: "사용량에 따라 표정이 달라져요", .en: "Reacts to your current usage"],
        "companion_character": [.ko: "캐릭터", .en: "Character"],
        "companion_character_desc": [.ko: "9가지 펫 중 하나를 골라요", .en: "Choose one of nine companions"],
        "companion_mimo_desc": [.ko: "노트북으로 함께 일하는 로봇", .en: "A laptop robot that works with you"],
        "companion_lumi_desc": [.ko: "페이스를 빛으로 알려주는 조명", .en: "A desk light that shows your pace"],
        "companion_kumo_desc": [.ko: "한도에 따라 날씨가 변하는 구름", .en: "A cloud whose weather follows usage"],
        "companion_dot_desc": [.ko: "코드가 흐르는 픽셀 생명체", .en: "A pixel creature filled with code"],
        "companion_navi_desc": [.ko: "Claude와 Codex를 도는 탐사 드론", .en: "A drone orbiting Claude and Codex"],
        "companion_bori_desc": [.ko: "꼬리와 표정이 풍부한 여우 연구원", .en: "An expressive fox researcher"],
        "companion_muru_desc": [.ko: "기록과 함께 자라는 버섯 친구", .en: "A mushroom friend that grows with history"],
        "companion_tori_desc": [.ko: "사용 속도를 날갯짓으로 전하는 새", .en: "A bird whose wings show your pace"],
        "companion_pico_desc": [.ko: "한도를 배터리처럼 느끼는 로봇 고양이", .en: "A robot cat that treats quota like a battery"],
        "companion_codex_desc": [.ko: "이 Mac의 Codex에서 선택한 펫", .en: "The pet selected in Codex on this Mac"],
        "codex_pet_missing": [.ko: "이 Mac의 Codex에서 펫을 선택해 주세요. 지원하지 않는 형식이면 펫이 표시되지 않습니다.", .en: "Select a pet in Codex on this Mac. Unsupported or missing sprites cannot be displayed."],
        "usage_history": [.ko: "사용량 추이 기록", .en: "Usage history"],
        "usage_history_local_desc": [.ko: "14일 동안 이 Mac에만 저장", .en: "Stored only on this Mac for 14 days"],
        "clear_usage_history": [.ko: "사용량 기록 지우기", .en: "Clear usage history"],
        "open_usage_history": [.ko: "사용량 그래프 열기", .en: "Open usage charts"],
        "usage_history_dashboard": [.ko: "사용량 기록", .en: "Usage history"],
        "mimo_sensitivity": [.ko: "반응 민감도", .en: "Reaction sensitivity"],
        "mimo_sensitivity_responsive": [.ko: "민감", .en: "Early"],
        "mimo_sensitivity_balanced": [.ko: "균형", .en: "Balanced"],
        "mimo_sensitivity_relaxed": [.ko: "느긋", .en: "Relaxed"],
        "mimo_sensitivity_threshold_format": [.ko: "집중 %.0f%% · 속도 %.0f%%p/h", .en: "Focus %.0f%% · pace %.0f%%p/h"],
        "mimo_animation": [.ko: "애니메이션", .en: "Animation"],
        "mimo_animation_desc": [.ko: "자동은 상태별로 움직임을 조절해요", .en: "Auto adjusts motion to the current state"],
        "mimo_animation_auto": [.ko: "자동", .en: "Auto"],
        "mimo_animation_lively": [.ko: "활발", .en: "Lively"],
        "mimo_animation_still": [.ko: "정지", .en: "Still"],
        "history_range_hour": [.ko: "1시간", .en: "1 hour"],
        "history_range_day": [.ko: "24시간", .en: "24 hours"],
        "history_range_week": [.ko: "7일", .en: "7 days"],
        "history_range_two_weeks": [.ko: "14일", .en: "14 days"],
        "history_scope_all": [.ko: "전체", .en: "All"],
        "history_scope_claude": [.ko: "Claude", .en: "Claude"],
        "history_scope_codex": [.ko: "Codex", .en: "Codex"],
        "history_chart_title": [.ko: "한도 사용률", .en: "Quota utilization"],
        "history_peak": [.ko: "최고 사용률", .en: "Peak usage"],
        "history_change": [.ko: "기간 변화", .en: "Range change"],
        "history_samples": [.ko: "기록 수", .en: "Samples"],
        "history_resets": [.ko: "감지한 초기화", .en: "Detected resets"],
        "history_empty_title": [.ko: "아직 표시할 기록이 없어요", .en: "No history to show yet"],
        "history_empty_desc": [.ko: "설정에서 기록을 켜면 5분 간격으로 이 Mac에만 저장해요.", .en: "Enable history in Settings to save five-minute samples on this Mac."],
        "history_tracking_off": [.ko: "기록이 꺼져 있어 새 데이터는 추가되지 않아요.", .en: "History is off, so new samples are not being added."],
        "history_pressure_explanation": [.ko: "최고 사용률은 표시 중인 Claude·Codex·Gemini의 5시간, 주간, 모델별 한도 가운데 가장 큰 값이며 합산이나 평균이 아닙니다.", .en: "Peak pressure is the highest visible Claude, Codex, or Gemini 5-hour, weekly, or model limit; it is not a sum or average."],
        "history_series_claude_five": [.ko: "Claude · 5시간", .en: "Claude · 5-hour"],
        "history_series_claude_weekly": [.ko: "Claude · 주간", .en: "Claude · weekly"],
        "history_series_codex_five": [.ko: "Codex · 5시간", .en: "Codex · 5-hour"],
        "history_series_codex_weekly": [.ko: "Codex · 주간", .en: "Codex · weekly"],
        "history_percent_format": [.ko: "%.0f%%", .en: "%.0f%%"],
        "history_delta_format": [.ko: "%+.1f%%p", .en: "%+.1f%%p"],
        "pet_mood_waiting": [.ko: "대기", .en: "Waiting"],
        "pet_mood_calm": [.ko: "편안함", .en: "Calm"],
        "pet_mood_focused": [.ko: "집중", .en: "Focused"],
        "pet_mood_sleepy": [.ko: "졸림", .en: "Sleepy"],
        "pet_mood_tired": [.ko: "지침", .en: "Tired"],
        "pet_mood_refreshed": [.ko: "회복", .en: "Refreshed"],
        "pet_message_waiting": [.ko: "연결을 기다리고 있어요", .en: "Waiting for a usage source"],
        "pet_message_waiting_alt1": [.ko: "사용량이 보이면 바로 알려줄게요", .en: "I'll speak up when usage appears"],
        "pet_message_waiting_alt2": [.ko: "Mimo가 조용히 대기 중이에요", .en: "Mimo is standing by quietly"],
        "pet_message_calm": [.ko: "가볍게 작업 중이에요", .en: "Working at an easy pace"],
        "pet_message_calm_alt1": [.ko: "지금 페이스가 딱 좋아요", .en: "This pace feels just right"],
        "pet_message_calm_alt2": [.ko: "한도가 아직 넉넉해요", .en: "There is plenty of limit left"],
        "pet_message_focused": [.ko: "집중해서 함께 작업 중이에요", .en: "Focused and working with you"],
        "pet_message_focused_alt1": [.ko: "사용량이 빠르게 올라가요", .en: "Usage is climbing quickly"],
        "pet_message_focused_alt2": [.ko: "Mimo도 집중해서 일해요", .en: "Mimo is focused and working too"],
        "pet_message_sleepy": [.ko: "조금 졸리기 시작했어요", .en: "Starting to feel sleepy"],
        "pet_message_sleepy_alt1": [.ko: "사용량이 많아요, 조금 쉬어가요", .en: "Usage is high; let's slow down a little"],
        "pet_message_sleepy_alt2": [.ko: "한도가 꽤 찼어요", .en: "The limit is getting quite full"],
        "pet_message_tired": [.ko: "한도가 가까워 잠깐 쉬고 싶어요", .en: "The limit is close; time for a pause"],
        "pet_message_tired_alt1": [.ko: "Mimo가 많이 지쳤어요", .en: "Mimo is feeling very tired"],
        "pet_message_tired_alt2": [.ko: "리셋 전까지 쉬어갈까요?", .en: "Shall we rest until the reset?"],
        "pet_message_refreshed": [.ko: "초기화되어 다시 생생해졌어요", .en: "Reset and feeling refreshed"],
        "pet_message_refreshed_alt1": [.ko: "한도가 돌아왔어요, 다시 출발!", .en: "The limit is back; ready to go"],
        "pet_message_refreshed_alt2": [.ko: "Mimo가 푹 쉬고 일어났어요", .en: "Mimo woke up well rested"],
        "pet_recent_tokens_format": [.ko: "1시간 +%@ 토큰", .en: "1h +%@ tokens"],
        "pet_recent_rate_format": [.ko: "1시간 +%.1f%%p", .en: "1h +%.1f%%p"],
        "pet_pressure_format": [.ko: "현재 부담 %.0f%%", .en: "Current pressure %.0f%%"],
        "pet_recent_tokens_short_format": [.ko: "1시간 +%@ tokens", .en: "1h +%@ tokens"],
        "pet_recent_rate_short_format": [.ko: "1시간 +%.1f%%p", .en: "1h +%.1f%%p"],
        "pet_pressure_short_format": [.ko: "현재 %.0f%%", .en: "Now %.0f%%"],
        "pet_waiting_detail": [.ko: "아직 기록이 없어요", .en: "No history yet"],

        // ==== 푸터 버튼 ====
        "show_widget": [.ko: "위젯 켜기", .en: "Show widget"],
        "hide_widget": [.ko: "위젯 숨기기", .en: "Hide widget"],
        "widget_hide_this": [.ko: "이 위젯 숨기기", .en: "Hide this widget"],
        "logout": [.ko: "로그아웃", .en: "Sign out"],
        "claude_logout": [.ko: "Claude 로그아웃", .en: "Sign out of Claude"],

        // ==== 로그인 페이지 ====
        "please_login": [.ko: "Claude에 로그인해 주세요", .en: "Please sign in to Claude"],
        "login_desc": [.ko: "사용량을 보려면 claude.ai 계정이 필요해요.", .en: "You need a claude.ai account to see usage."],
        "login_action": [.ko: "로그인하기", .en: "Sign in"],
        "quit": [.ko: "종료", .en: "Quit"],

        // ==== 로딩 / 에러 ====
        "loading": [.ko: "불러오는 중…", .en: "Loading…"],
        "retry": [.ko: "다시 시도", .en: "Try again"],
        "load_failed": [.ko: "불러오기 실패", .en: "Load failed"],
        "login_required": [.ko: "메뉴바에서 로그인해 주세요", .en: "Please sign in from the menu bar"],
        "no_cookie": [.ko: "로그인이 필요해요", .en: "Sign-in required"],
        "session_expired": [.ko: "세션이 만료됐어요", .en: "Session expired"],
        "decode_failed": [.ko: "데이터를 읽지 못했어요", .en: "Couldn't read data"],
        "usage_unavailable": [.ko: "표시할 수 있는 사용량 한도가 없어요", .en: "No usage limits are available"],
        "network_error_prefix": [.ko: "네트워크 오류: ", .en: "Network error: "],
        "openai_not_connected": [.ko: "ChatGPT 또는 Codex 앱 로그인이 필요해요", .en: "Sign in to the ChatGPT or Codex app"],
        "openai_connect_desc": [.ko: "앱 로그인 정보를 자동으로 읽어 사용량을 표시해요.", .en: "Usage is read automatically from your app sign-in."],
        "openai_session_expired": [.ko: "ChatGPT/Codex 세션을 새로고침해 주세요", .en: "Refresh your ChatGPT/Codex session"],
        "openai_decode_failed": [.ko: "Codex 사용량 데이터를 읽지 못했어요", .en: "Couldn't read Codex usage data"],
        "open_usage_page": [.ko: "사용량 페이지 열기", .en: "Open usage page"],

        // ==== 설정 창 헤더 ====
        "settings_title": [.ko: "설정", .en: "Settings"],

        // ==== 설정 섹션 헤더 ====
        "section_theme": [.ko: "디자인 테마", .en: "Design Theme"],
        "section_widget": [.ko: "위젯", .en: "Widget"],
        "section_account": [.ko: "계정", .en: "Account"],
        "section_language": [.ko: "언어", .en: "Language"],
        "section_notifications": [.ko: "알림 및 업데이트", .en: "Notifications & Updates"],
        "notifications_usage": [.ko: "사용량 70% · 90% 경고", .en: "Usage warnings at 70% and 90%"],
        "notifications_reset": [.ko: "사용량 초기화 알림", .en: "Usage reset notifications"],
        "notifications_connection": [.ko: "로그인 만료 · 조회 실패 알림", .en: "Sign-in expiry and connection alerts"],
        "notifications_test": [.ko: "테스트 알림", .en: "Test notification"],
        "notifications_request": [.ko: "알림 권한 요청", .en: "Request permission"],
        "notifications_checking": [.ko: "알림 권한 확인 중", .en: "Checking permission"],
        "notifications_banners_off": [.ko: "알림 허용됨 · 배너 표시 꺼짐", .en: "Permission granted · banners disabled"],
        "notifications_test_sent": [.ko: "테스트 알림을 macOS에 전달했습니다.", .en: "Test notification submitted to macOS."],
        "notifications_test_body": [.ko: "ClaudeUsage 알림이 연결되었습니다.", .en: "ClaudeUsage notifications are ready."],
        "notifications_allowed": [.ko: "macOS 알림 허용됨", .en: "macOS notifications allowed"],
        "notifications_denied": [.ko: "macOS 알림 차단됨", .en: "Blocked in macOS settings"],
        "notifications_not_requested": [.ko: "알림 권한 요청 전", .en: "Permission not requested"],
        "notifications_open_settings": [.ko: "macOS 알림 설정 열기", .en: "Open macOS notification settings"],
        "notifications_permission_error": [.ko: "macOS가 알림 권한 요청을 처리하지 못했습니다. 알림 설정을 확인한 뒤 다시 요청해 주세요.", .en: "macOS couldn't process the permission request. Check notification settings, then retry."],
        "notifications_delivery_error": [.ko: "알림을 보내지 못했습니다. macOS 알림 설정을 확인해 주세요.", .en: "Couldn't send the notification. Check macOS notification settings."],
        "notifications_usage_body": [.ko: "%@ 사용량이 %d%%입니다.", .en: "%@ usage is at %d%%."],
        "notifications_reset_body": [.ko: "%@ 사용량이 초기화되었습니다.", .en: "%@ usage has reset."],
        "notifications_login_body": [.ko: "로그인 세션이 만료되었습니다. ClaudeUsage에서 연결 상태를 확인해 주세요.", .en: "Your sign-in session expired. Check the connection in ClaudeUsage."],
        "notifications_connection_body": [.ko: "사용량 조회가 연속 3회 실패했습니다. 표시된 값은 최신 정보가 아닐 수 있습니다.", .en: "Three consecutive usage refreshes failed. Displayed values may be out of date."],
        "updates_automatic": [.ko: "새 버전 자동 확인 (하루 1회)", .en: "Check for updates daily"],
        "updates_check": [.ko: "업데이트 확인", .en: "Check for updates"],
        "updates_checking": [.ko: "확인 중…", .en: "Checking…"],
        "updates_current": [.ko: "설치 가능한 새 버전이 없습니다.", .en: "No installable update available."],
        "updates_error": [.ko: "업데이트 확인 실패. 잠시 후 다시 시도해 주세요.", .en: "Update check failed. Try again later."],
        "updates_available": [.ko: "%@ 업데이트 가능", .en: "%@ is available"],
        "updates_prompt": [.ko: "현재 버전 %@ → 새 버전 %@\nGitHub 릴리즈에서 설치 파일을 받을 수 있습니다. 자동으로 설치하지 않습니다.", .en: "Installed: %@ → New: %@\nDownload the installer from GitHub Releases. Nothing will be installed automatically."],
        "updates_open_release": [.ko: "릴리즈 열기", .en: "Open release"],
        "updates_later": [.ko: "나중에", .en: "Later"],
        "section_services": [.ko: "표시할 서비스", .en: "Services"],
        "services_desc": [.ko: "끈 서비스는 메뉴 막대·드롭다운·위젯에서 빠지고 사용량도 가져오지 않아요. 하나는 꼭 켜져 있어야 해요.",
                          .en: "A service you turn off disappears from the menu bar, dropdown and widget, and its usage isn't fetched. At least one must stay on."],
        "services_last_one_help": [.ko: "하나는 꼭 켜져 있어야 해요", .en: "At least one service must stay on"],
        "services_shown": [.ko: "표시", .en: "Shown"],
        "provider_hidden": [.ko: "숨김", .en: "Hidden"],
        "widget_single_service_desc": [.ko: "서비스를 하나만 켜서 위젯이 한 장으로 보여요", .en: "Only one service is on, so the widget shows a single card"],

        // ==== 테마 ====
        "theme_daangn": [.ko: "당근", .en: "Daangn"],
        "theme_toss": [.ko: "토스", .en: "Toss"],
        "theme_hybrid": [.ko: "하이브리드", .en: "Hybrid"],
        "theme_daangn_sub": [.ko: "기존 주황색 링과 둥근 숫자", .en: "Classic orange rings and rounded numbers"],
        "theme_toss_sub": [.ko: "기존 파란색 막대와 간결한 숫자", .en: "Classic blue bars and clean numbers"],
        "theme_hybrid_sub": [.ko: "기존 그라데이션 막대와 강조 숫자", .en: "Classic gradient bars and bold numbers"],
        "theme_donut": [.ko: "도넛", .en: "Donut"],
        "theme_halo": [.ko: "헤일로 바", .en: "Halo Bar"],
        "theme_aura": [.ko: "오라", .en: "Aura"],
        "theme_donut_sub": [.ko: "파랑에서 빨강으로 이어지는 도넛", .en: "A ring that runs from blue to red"],
        "theme_halo_sub": [.ko: "빛이 번지는 그라데이션 막대", .en: "A gradient bar with a soft glow"],
        "theme_aura_sub": [.ko: "사용량만큼 퍼지는 빛", .en: "A glow that spreads with usage"],

        // ==== 위젯 설정 ====
        "always_on_top": [.ko: "항상 위에 표시", .en: "Always on top"],
        "always_on_top_on_desc": [.ko: "다른 윈도우 위에 항상 떠 있어요", .en: "Stays above other windows"],
        "always_on_top_off_desc": [.ko: "다른 윈도우 아래로 들어갈 수 있어요", .en: "Can go behind other windows"],
        "widget_layout": [.ko: "위젯 배치", .en: "Widget layout"],
        "widget_layout_stacked": [.ko: "세로", .en: "Stack"],
        "widget_layout_horizontal": [.ko: "가로", .en: "Wide"],
        "widget_layout_paged": [.ko: "전환", .en: "Pages"],
        "widget_layout_separate": [.ko: "분리", .en: "Split"],
        "widget_layout_stacked_desc": [.ko: "선택한 서비스를 세로로 이어서 표시", .en: "Show selected services in one vertical widget"],
        "widget_layout_horizontal_desc": [.ko: "두 사용량을 좌우로 나란히 표시", .en: "Place both providers side by side"],
        "widget_layout_paged_desc": [.ko: "작은 위젯에서 화살표로 전환", .en: "Switch providers with arrows in a compact widget"],
        "widget_layout_separate_desc": [.ko: "선택한 서비스를 독립된 위젯으로 표시", .en: "Show selected services as independent widgets"],
        "separate_widgets": [.ko: "분리해서 표시할 위젯", .en: "Separate widgets to show"],
        "show_claude_widget": [.ko: "Claude 위젯", .en: "Claude widget"],
        "show_openai_widget": [.ko: "Codex 위젯", .en: "Codex widget"],
        "show_spark_limits": [.ko: "GPT-5.3-Codex-Spark 표시", .en: "Show GPT-5.3-Codex-Spark"],
        "show_spark_limits_desc": [.ko: "필요할 때만 전용 5시간·주간 한도를 표시", .en: "Show its dedicated 5-hour and weekly limits only when needed"],
        "widget_previous_provider": [.ko: "이전 사용량", .en: "Previous provider"],
        "widget_next_provider": [.ko: "다음 사용량", .en: "Next provider"],
        "widget_headroom": [.ko: "최소 여유", .en: "Least headroom"],
        "widget_next_reset": [.ko: "다음 초기화", .en: "Next reset"],
        "widget_reset_credits": [.ko: "초기화권", .en: "Reset passes"],
        "widget_reset_credits_none": [.ko: "없음", .en: "None"],
        "widget_reset_credits_count": [.ko: "%d장", .en: "%d"],
        "widget_reset_credits_expiry": [.ko: "%d장 · %d/%d", .en: "%d · %d/%d"],
        "widget_recent_activity": [.ko: "최근 1시간", .en: "Last hour"],
        "widget_today_tokens": [.ko: "오늘 토큰", .en: "Tokens today"],
        "today_tokens_details": [.ko: "오늘 토큰 상세", .en: "Today's token details"],
        "today_cost_title": [.ko: "오늘 토큰 비용 추정", .en: "Estimated token cost today"],
        "history_cost_today_only": [.ko: "비용은 위에서 선택한 기간과 관계없이 오늘 기준입니다. 과거 비용은 저장하지 않았으므로 기간별 비용 그래프는 제공하지 않습니다.", .en: "Costs cover today, independently of the selected chart range. Past costs were not stored, so a historical cost chart is not available."],
        "today_cost_coverage": [.ko: "이 Mac에서 확인한 기록 중 단가를 아는 요청만 합산합니다. 미확인 내역은 제외됩니다.", .en: "Only available, priced requests on this Mac are included. Unverified records are excluded."],
        "today_cost_disabled": [.ko: "로컬 사용 내역 기록을 켜면 비용을 추정합니다.", .en: "Enable local usage history to estimate costs."],
        "today_cost_explanation": [.ko: "Standard API 단가로 환산한 참고 금액이며 구독 요금·실제 청구액이 아닙니다. 다른 기기·클라우드 세션, Gemini, 속도 옵션·지역 할증 및 도구 요금은 포함하지 않습니다. 최대 5분 간격으로 갱신합니다.", .en: "A Standard API-rate estimate, not your subscription bill. Other devices, cloud sessions, Gemini, speed/region premiums and tool charges are excluded. Refreshes at most every 5 minutes."],
        "today_cost_partial": [.ko: "%d건 반영 · %d건 단가/사용량 미확인 · 일부 기록", .en: "%d priced · %d unpriced · partial records"],
        "today_cost_price_date": [.ko: "단가 확인: %@ · USD", .en: "Prices checked: %@ · USD"],
        "today_tokens_pending": [.ko: "집계 대기", .en: "Pending"],
        "today_tokens_partial": [.ko: "일부 %@", .en: "Partial %@"],
        "today_tokens_disabled": [.ko: "로컬 집계 꺼짐", .en: "Local counting off"],
        "today_tokens_unavailable": [.ko: "조회 불가", .en: "Unavailable"],
        "today_tokens_claude_source": [.ko: "이 Mac의 Claude Code · 캐시 포함", .en: "Claude Code on this Mac · includes cache"],
        "today_tokens_codex_source": [.ko: "Codex 계정 · 서버 일별 집계", .en: "Codex account · server daily totals"],
        "today_tokens_codex_pending": [.ko: "서버가 오늘 날짜의 토큰을 아직 제공하지 않았습니다.", .en: "The server has not provided tokens for today's date yet."],
        "today_tokens_last_report": [.ko: "Codex 최근 서버 집계", .en: "Latest Codex server total"],
        "today_tokens_unit": [.ko: "토큰", .en: "tokens"],
        "widget_history_off": [.ko: "기록 꺼짐", .en: "History off"],
        "widget_reset_detected": [.ko: "초기화됨", .en: "Reset detected"],
        "widget_recent_tokens_value": [.ko: "+%@ 토큰", .en: "+%@ tok"],
        "widget_no_recent_change": [.ko: "변화 없음", .en: "No change"],
        "widget_collecting_history": [.ko: "기록 수집 중", .en: "Collecting"],

        // ==== Appearance (다크/라이트) ====
        "section_appearance": [.ko: "화면 모드", .en: "Appearance"],
        "appearance_auto": [.ko: "자동", .en: "Auto"],
        "appearance_light": [.ko: "라이트", .en: "Light"],
        "appearance_dark": [.ko: "다크", .en: "Dark"],

        // ==== 위젯 헤더 ====
        "claude_short": [.ko: "Claude", .en: "Claude"],
        "openai_short": [.ko: "Codex", .en: "Codex"],

        // ==== 코멘트 (당근 톤) ====
        "comment_relaxed": [.ko: "아직 여유로워요 🙂", .en: "Plenty of room 🙂"],
        "comment_moderate": [.ko: "적당히 쓰는 중이에요 😊", .en: "Pacing well 😊"],
        "comment_slow_down_week": [.ko: "조금만 아껴 써요 😯", .en: "Slow down a bit 😯"],
        "comment_slow_down_window": [.ko: "속도 조절이 필요해요 ⚡", .en: "Take it easy ⚡"],
        "comment_almost_done_week": [.ko: "이번 주 거의 다 썼어요 🥲", .en: "Almost out this week 🥲"],
        "comment_almost_done_window": [.ko: "이번 윈도우 거의 다 썼어요 🚨", .en: "Window nearly out 🚨"],

        // ==== 코멘트 (하이브리드 톤) ====
        "comment_h_plenty": [.ko: "충분히 여유", .en: "Plenty left"],
        "comment_h_pace": [.ko: "적당한 페이스", .en: "Good pace"],
        "comment_h_slow": [.ko: "속도 조절", .en: "Slow down"],
        "comment_h_limit": [.ko: "한도 임박", .en: "Near limit"],

        // ==== 뱃지 ====
        "badge_short": [.ko: "SHORT", .en: "SHORT"],
        "badge_long": [.ko: "LONG", .en: "LONG"],

        // ==== 리셋 표시 ====
        "resetting": [.ko: "리셋 중", .en: "Resetting"],

        // ==== 로그인 창 ====
        "login_window_title": [.ko: "Claude 로그인", .en: "Sign in to Claude"],
        "login_reload": [.ko: "새로고침", .en: "Reload"],
        "login_clear_data": [.ko: "초기화", .en: "Reset"],
        "loading_status": [.ko: "불러오는 중…", .en: "Loading…"],
        "login_email_hint": [.ko: "이 창은 이메일 로그인용입니다. Google 계정은 브라우저 연결을 선택해 주세요.", .en: "Use email in this window. For Google accounts, choose Browser connection."],
        "login_browser_hint": [.ko: "선택한 브라우저에서 로그인한 뒤, 연결 창에서 로그인 연결을 눌러 주세요.", .en: "Sign in in the selected browser, then return to the connection window."],
        "login_browser_open": [.ko: "브라우저 로그인", .en: "Browser sign-in"],
        "login_browser_session": [.ko: "브라우저 연결", .en: "Browser connection"],
        "browser_label": [.ko: "브라우저", .en: "Browser"],
        "browser_profile": [.ko: "프로필", .en: "Profile"],
        "browser_no_profiles": [.ko: "프로필 없음", .en: "No profiles found"],
        "browser_reload_profiles": [.ko: "프로필 새로고침", .en: "Refresh profiles"],
        "browser_open_selected": [.ko: "선택한 브라우저에서 로그인", .en: "Sign in in selected browser"],
        "browser_connect_selected": [.ko: "로그인 연결", .en: "Connect session"],
        "browser_manual": [.ko: "고급: 세션 직접 입력", .en: "Advanced: enter session manually"],
        "browser_one_time_connection": [.ko: "이번 수동 연결", .en: "This manual connection"],
        "gemini_automatic_connection": [.ko: "자동 재연결", .en: "Automatic reconnection"],
        "browser_session_consent": [.ko: "이번 연결을 위해 선택한 프로필의 로그인 세션을 읽고, 사용량 조회용으로 이 Mac의 키체인에 저장하는 데 동의합니다. (1회 동의)", .en: "For this connection, allow reading the selected profile's session and storing it in this Mac's Keychain for usage checks. (One-time consent)"],
        "browser_claude_privacy": [.ko: "Claude 세션만 사용합니다. macOS가 브라우저의 Safe Storage 키체인 접근을 요청할 수 있습니다. Safari는 전체 디스크 접근 권한이 필요할 수 있습니다.", .en: "Only the Claude session is used. macOS may request access to the browser's Safe Storage Keychain item. Safari may require Full Disk Access."],
        "browser_gemini_privacy": [.ko: "Google 로그인 세션은 민감한 계정 자격 증명입니다. Gemini 조회에만 사용하며 공식 외부 API는 아닙니다. Safe Storage 키체인 접근 또는 Safari의 전체 디스크 접근 권한이 필요할 수 있습니다.", .en: "Google sessions are sensitive account credentials. They are used only for Gemini checks, not through an official public API. Safe Storage Keychain access or Safari Full Disk Access may be required."],
        "browser_consent_required": [.ko: "세션 접근에 먼저 동의해 주세요.", .en: "Consent is required before session access."],
        "browser_no_session": [.ko: "선택한 프로필에서 유효한 로그인을 찾지 못했습니다. 해당 브라우저에서 로그인한 뒤 프로필을 새로고침하고 다시 연결해 주세요.", .en: "No valid session in this profile. Sign in in that browser, refresh profiles, and reconnect."],
        "browser_access_denied": [.ko: "브라우저 세션 접근이 거부되었습니다. macOS의 Safe Storage 키체인 권한을 확인해 주세요. Safari는 전체 디스크 접근이 필요할 수 있습니다. 다른 프로필로 자동 전환하지 않았습니다.", .en: "Browser session access was denied. Check macOS Safe Storage Keychain permission. Safari may need Full Disk Access. No other profile was tried."],
        "browser_read_failed": [.ko: "브라우저 세션을 읽지 못했습니다. 브라우저에서 다시 로그인하거나 고급 입력을 사용해 주세요. 기존 연결은 유지됩니다.", .en: "Could not read the browser session. Sign in again or use advanced input. The existing connection is unchanged."],
        "browser_ambiguous": [.ko: "프로필에 서로 다른 세션이 있어 연결하지 않았습니다. 해당 사이트에서 로그아웃 후 다시 로그인해 주세요.", .en: "Conflicting sessions were found in this profile. Sign out of the site and sign in again."],
        "browser_unavailable": [.ko: "선택한 브라우저를 열지 못했습니다. 설치 여부를 확인하거나 직접 열어 주세요.", .en: "Could not open the selected browser. Check its installation or open it yourself."],
        "browser_connected": [.ko: "연결되었습니다. 사용량 조회를 확인했습니다.", .en: "Connected. Usage was fetched successfully."],
        "login_session_privacy": [.ko: "Claude sessionKey는 비밀번호처럼 취급해 주세요. 검증 후 이 Mac의 Keychain에만 저장합니다. 브라우저 세션 읽기는 동의 후 연결할 때만 수행합니다.", .en: "Treat your Claude sessionKey like a password. It is stored only in this Mac's Keychain after validation. Browser sessions are read only with consent when connecting."],
        "login_session_help": [.ko: "sessionKey 위치", .en: "Locate sessionKey"],
        "login_session_steps": [.ko: "브라우저에서 claude.ai에 Google로 로그인한 후 개발자 도구를 여세요.\nChrome/Edge: Application → Cookies → https://claude.ai\nSafari: 개발자 도구 → Storage → Cookies\nsessionKey 항목의 값만 입력하세요. 쿠키 전체나 Google 토큰은 입력하지 마세요. 연결 후 클립보드의 키를 지워 주세요.", .en: "Sign in to claude.ai with Google in your browser, then open Developer Tools.\nChrome/Edge: Application → Cookies → https://claude.ai\nSafari: Web Inspector → Storage → Cookies\nEnter only the sessionKey value, not the full cookie list or any Google token. Clear the key from your clipboard afterward."],
        "login_cancel": [.ko: "취소", .en: "Cancel"],
        "login_session_connect": [.ko: "검증 후 연결", .en: "Validate & connect"],
        "login_keychain_error": [.ko: "Keychain에 세션을 저장하지 못했습니다. Keychain 접근 허용 상태를 확인해 주세요.", .en: "Couldn't save the session in Keychain. Check Keychain access permissions."],
        "login_session_invalid": [.ko: "Claude의 sessionKey 값만 입력해 주세요. 전체 쿠키나 명령문은 지원하지 않습니다.", .en: "Enter only a Claude sessionKey value. Full cookie headers and commands aren't accepted."],
        "login_session_rejected": [.ko: "세션을 확인하지 못했습니다. 만료 여부와 네트워크를 확인해 주세요. 기존 세션은 변경하지 않았습니다.", .en: "Couldn't validate the session. Check its expiry and your connection. The existing session was not changed."],
    ]
}
