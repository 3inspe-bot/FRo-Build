// ==WindhawkMod==
// @id              fro-start
// @name            FRo Start
// @description     The FRo Start menu in place of the Windows one; its look and theme are set here
// @version         1.0.0
// @author          F4RIS
// @include         FRoMods-Mod.exe
// @architecture    x86-64
// @compilerOptions -ld2d1 -ldwrite -lole32 -loleaut32 -luuid -lshell32 -lshlwapi -ldwmapi -lpowrprof -lsecur32 -lshcore -lgdi32 -luser32 -ladvapi32
// ==/WindhawkMod==

// ==WindhawkModReadme==
/*
# FRo Start

The Start menu of FRo, by F4RIS. It opens with the Windows key and with the
Start button of the taskbar, in place of the Windows Start menu, and runs in a
small process of its own.

* Search: type right away; Enter opens the first app, or runs what you typed
  (`cmd`, `regedit`, `control`) when no app matches.
* Pinned apps, then all apps.
* Lock, sign out, sleep, restart and shut down at the bottom, beside FRo Files
  and Settings.

## Its look

Everything you see is set on the Settings tab of this mod, and applies as soon
as it is saved: the theme (FRo Black, Dark, Light, Glass), each colour, the
corners, the size, the font, the icon size, the columns of the pinned apps,
where it opens, the transparency and the glass behind it.

A colour is written `#RRGGBB`, or `#AARRGGBB` with its transparency first. An
empty colour takes the theme's.
*/
// ==/WindhawkModReadme==

// ==WindhawkModSettings==
/*
- theme: froBlack
  $name: Theme
  $description: The colours every empty colour below takes
  $options:
  - froBlack: FRo Black
  - dark: Dark
  - light: Light
  - glass: Glass (black, see-through, with blur behind)
- colors:
  - background: ""
    $name: Background
  - surface: ""
    $name: Search box and cards
  - hover: ""
    $name: Under the pointer and selected
  - text: ""
    $name: Text
  - subtext: ""
    $name: Headings and second lines
  - accent: ""
    $name: Accent (caret, selection mark)
  - border: ""
    $name: Border (empty for the theme's, "none" for no border)
  $name: Colours
  $description: "#RRGGBB or #AARRGGBB; empty takes the theme's"
- backdrop: theme
  $name: Behind the menu
  $options:
  - theme: As the theme says
  - none: Nothing (solid)
  - acrylic: Acrylic blur
  - mica: Mica
- opacity: 100
  $name: Opacity (%)
  $description: The whole menu, 30 to 100. Used when nothing is behind it.
- corners: round
  $name: Corners
  $options:
  - round: Round
  - small: Slightly round
  - square: Square
- width: 640
  $name: Width
- height: 720
  $name: Height
- position: startButton
  $name: Where it opens
  $options:
  - startButton: Above the Start button
  - left: At the left of the screen
  - center: In the middle of the screen
- margin: 12
  $name: Gap above the taskbar
- font: Segoe UI Variable Text
  $name: Font
- fontSize: 13
  $name: Text size
- iconSize: 32
  $name: Icon size (pinned)
- listIconSize: 24
  $name: Icon size (lists)
- columns: 6
  $name: Pinned apps per row
- showAllApps: true
  $name: All apps under the pinned ones
- showUserName: true
  $name: Show the user name
- animation: true
  $name: Slide up when opening
- searchText: Search apps, or type a command
  $name: Text in the empty search box
- pinned:
  - FRo Files
  - FRo TManager
  - FRo Notes
  - FRo Photos
  - FRo Player
  - FRo Mods
  - Settings
  - Control Panel
  $name: Pinned apps
  $description: Names as they are in All apps
- winKey: true
  $name: The Windows key opens FRo Start
- winS: true
  $name: Win+S opens FRo Start with its search
- startButton: true
  $name: The taskbar's Start button opens FRo Start
  $description: Turn off when Windows' own Start menu is kept, or both open
- winShiftS: true
  $name: Win+Shift+S takes a screenshot with FRo Files
- startButtonMouse: false
  $name: Catch Start button clicks with the mouse
  $description: Only when clicking Start does nothing. Adds a mouse hook, which games may feel
*/
// ==/WindhawkModSettings==

#define SECURITY_WIN32
#include <windows.h>
#include <windowsx.h>
#include <shlobj.h>
#include <shobjidl.h>
#include <shellapi.h>
#include <shlwapi.h>
#include <shellscalingapi.h>
#include <dwmapi.h>
#include <d2d1.h>
#include <dwrite.h>
#include <uiautomation.h>
#include <powrprof.h>
#include <security.h>

#include <algorithm>
#include <atomic>
#include <cstdarg>
#include <cstdio>
#include <memory>
#include <mutex>
#include <string>
#include <thread>
#include <vector>

#include <windhawk_tool_mod.h>

// ------------------------------------------------------------------ messages

enum : UINT {
    WM_FRO_TOGGLE = WM_APP + 1,      // Windows key, Start button
    WM_FRO_SEARCH = WM_APP + 2,      // Win+S
    WM_FRO_SETTINGS = WM_APP + 3,    // the mod's settings changed
    WM_FRO_APPS = WM_APP + 4,        // the app list was read again
    WM_FRO_QUIT = WM_APP + 5,
    WM_FRO_SNIP = WM_APP + 6,        // Win+Shift+S
    WM_FRO_BUTTONS = WM_APP + 7,     // the Start buttons were found again
};

enum : UINT_PTR { TIMER_ANIM = 1, TIMER_CARET = 2, TIMER_CATCH = 3 };

// ------------------------------------------------------------------ settings

struct Colors {
    D2D1_COLOR_F background, surface, hover, text, subtext, accent, border;
    bool noBorder = false;
};

enum class Backdrop { None, Acrylic, Mica };
enum class Corners { Round, Small, Square };
enum class Position { StartButton, Left, Center };

struct Settings {
    std::wstring theme;
    Colors colors{};
    Backdrop backdrop = Backdrop::None;
    int opacity = 100;
    Corners corners = Corners::Round;
    int width = 640, height = 720, margin = 12;
    Position position = Position::StartButton;
    std::wstring font = L"Segoe UI Variable Text";
    int fontSize = 13, iconSize = 32, listIconSize = 24, columns = 6;
    bool showAllApps = true, showUserName = true, animation = true;
    std::wstring searchText;
    std::vector<std::wstring> pinned;
    bool winKey = true, winS = true, winShiftS = true, startButton = true, startButtonMouse = false;
};

static D2D1_COLOR_F Rgba(UINT32 argb) {
    return D2D1::ColorF(((argb >> 16) & 0xFF) / 255.f, ((argb >> 8) & 0xFF) / 255.f,
                        (argb & 0xFF) / 255.f, ((argb >> 24) & 0xFF) / 255.f);
}

// "#RRGGBB" or "#AARRGGBB"; false for anything else (an empty text included)
static bool ParseColor(const std::wstring& s, D2D1_COLOR_F* out) {
    std::wstring t = s;
    t.erase(std::remove_if(t.begin(), t.end(), iswspace), t.end());
    if (!t.empty() && t[0] == L'#') t.erase(0, 1);
    if (t.size() != 6 && t.size() != 8) return false;
    for (wchar_t c : t)
        if (!iswxdigit(c)) return false;
    UINT32 v = wcstoul(t.c_str(), nullptr, 16);
    if (t.size() == 6) v |= 0xFF000000u;
    *out = Rgba(v);
    return true;
}

static std::wstring StringSetting(PCWSTR name) {
    PCWSTR v = Wh_GetStringSetting(name);
    std::wstring s = v ? v : L"";
    Wh_FreeStringSetting(v);
    return s;
}

static Colors ThemeColors(const std::wstring& theme) {
    Colors c{};
    if (theme == L"light") {
        c = {Rgba(0xFFF3F3F3), Rgba(0xFFFFFFFF), Rgba(0xFFE3E3E3), Rgba(0xFF000000),
             Rgba(0xFF5F5F5F), Rgba(0xFF404040), Rgba(0xFFD0D0D0)};
    } else if (theme == L"dark") {
        c = {Rgba(0xFF1C1C1C), Rgba(0xFF2A2A2A), Rgba(0xFF353535), Rgba(0xFFFFFFFF),
             Rgba(0xFFA0A0A0), Rgba(0xFFB0B0B0), Rgba(0xFF3A3A3A)};
    } else if (theme == L"glass") {
        c = {Rgba(0x99000000), Rgba(0x33FFFFFF), Rgba(0x40FFFFFF), Rgba(0xFFFFFFFF),
             Rgba(0xFFB8B8B8), Rgba(0xFFFFFFFF), Rgba(0x40FFFFFF)};
    } else {  // FRo Black: true black, grey, nothing blue
        c = {Rgba(0xFF000000), Rgba(0xFF141414), Rgba(0xFF1F1F1F), Rgba(0xFFFFFFFF),
             Rgba(0xFF9A9A9A), Rgba(0xFFFFFFFF), Rgba(0xFF262626)};
    }
    return c;
}

static Settings LoadSettings() {
    Settings s;
    s.theme = StringSetting(L"theme");
    s.colors = ThemeColors(s.theme);
    struct { PCWSTR name; D2D1_COLOR_F* field; } fields[] = {
        {L"colors.background", &s.colors.background}, {L"colors.surface", &s.colors.surface},
        {L"colors.hover", &s.colors.hover},           {L"colors.text", &s.colors.text},
        {L"colors.subtext", &s.colors.subtext},       {L"colors.accent", &s.colors.accent},
        {L"colors.border", &s.colors.border},
    };
    for (auto& f : fields) {
        std::wstring v = StringSetting(f.name);
        if (f.field == &s.colors.border && _wcsicmp(v.c_str(), L"none") == 0) {
            s.colors.noBorder = true;
            continue;
        }
        D2D1_COLOR_F col;
        if (ParseColor(v, &col)) *f.field = col;
    }

    std::wstring b = StringSetting(L"backdrop");
    if (b == L"acrylic") s.backdrop = Backdrop::Acrylic;
    else if (b == L"mica") s.backdrop = Backdrop::Mica;
    else if (b == L"none") s.backdrop = Backdrop::None;
    else s.backdrop = s.theme == L"glass" ? Backdrop::Acrylic : Backdrop::None;

    s.opacity = std::clamp(Wh_GetIntSetting(L"opacity"), 30, 100);
    std::wstring c = StringSetting(L"corners");
    s.corners = c == L"square" ? Corners::Square : c == L"small" ? Corners::Small : Corners::Round;
    s.width = std::clamp(Wh_GetIntSetting(L"width"), 320, 2000);
    s.height = std::clamp(Wh_GetIntSetting(L"height"), 300, 2000);
    s.margin = std::clamp(Wh_GetIntSetting(L"margin"), 0, 200);
    std::wstring p = StringSetting(L"position");
    s.position = p == L"left" ? Position::Left : p == L"center" ? Position::Center : Position::StartButton;
    s.font = StringSetting(L"font");
    if (s.font.empty()) s.font = L"Segoe UI Variable Text";
    s.fontSize = std::clamp(Wh_GetIntSetting(L"fontSize"), 8, 32);
    s.iconSize = std::clamp(Wh_GetIntSetting(L"iconSize"), 16, 96);
    s.listIconSize = std::clamp(Wh_GetIntSetting(L"listIconSize"), 16, 64);
    s.columns = std::clamp(Wh_GetIntSetting(L"columns"), 1, 12);
    s.showAllApps = Wh_GetIntSetting(L"showAllApps") != 0;
    s.showUserName = Wh_GetIntSetting(L"showUserName") != 0;
    s.animation = Wh_GetIntSetting(L"animation") != 0;
    s.searchText = StringSetting(L"searchText");
    for (int i = 0; i < 200; i++) {
        PCWSTR v = Wh_GetStringSetting(L"pinned[%d]", i);
        bool any = v && *v;
        if (any) s.pinned.push_back(v);
        Wh_FreeStringSetting(v);
        if (!any) break;
    }
    s.winKey = Wh_GetIntSetting(L"winKey") != 0;
    s.winS = Wh_GetIntSetting(L"winS") != 0;
    s.startButton = Wh_GetIntSetting(L"startButton") != 0;
    s.startButtonMouse = Wh_GetIntSetting(L"startButtonMouse") != 0;
    s.winShiftS = Wh_GetIntSetting(L"winShiftS") != 0;
    return s;
}

// ------------------------------------------------------------------ apps

struct Icon {
    UINT w = 0, h = 0;
    std::vector<BYTE> pixels;  // BGRA, premultiplied, top-down
};

struct App {
    std::wstring name, lower, parsing;
    std::shared_ptr<Icon> big, small;
};

static std::wstring Lower(std::wstring s) {
    if (!s.empty()) CharLowerBuffW(s.data(), (DWORD)s.size());
    return s;
}

static std::shared_ptr<Icon> IconOf(IShellItem* item, int px) {
    IShellItemImageFactory* f = nullptr;
    if (FAILED(item->QueryInterface(IID_PPV_ARGS(&f)))) return nullptr;
    HBITMAP hbm = nullptr;
    SIZE sz{px, px};
    HRESULT hr = f->GetImage(sz, SIIGBF_ICONONLY | SIIGBF_BIGGERSIZEOK, &hbm);
    f->Release();
    if (FAILED(hr) || !hbm) return nullptr;
    auto icon = std::make_shared<Icon>();
    BITMAP bm{};
    GetObject(hbm, sizeof(bm), &bm);
    icon->w = (UINT)bm.bmWidth;
    icon->h = (UINT)bm.bmHeight;
    icon->pixels.resize((size_t)icon->w * icon->h * 4);
    BITMAPINFO bi{};
    bi.bmiHeader.biSize = sizeof(bi.bmiHeader);
    bi.bmiHeader.biWidth = (LONG)icon->w;
    bi.bmiHeader.biHeight = -(LONG)icon->h;
    bi.bmiHeader.biPlanes = 1;
    bi.bmiHeader.biBitCount = 32;
    bi.bmiHeader.biCompression = BI_RGB;
    HDC dc = GetDC(nullptr);
    int lines = GetDIBits(dc, hbm, 0, icon->h, icon->pixels.data(), &bi, DIB_RGB_COLORS);
    ReleaseDC(nullptr, dc);
    DeleteObject(hbm);
    if (lines == 0 || icon->w == 0) return nullptr;
    return icon;
}

// Every app of the Start menu: shell:AppsFolder, desktop programs and Store apps alike
static std::vector<App> ReadApps(int bigPx, int smallPx) {
    std::vector<App> apps;
    IShellItem* folder = nullptr;
    if (FAILED(SHGetKnownFolderItem(FOLDERID_AppsFolder, KF_FLAG_DEFAULT, nullptr, IID_PPV_ARGS(&folder))))
        return apps;
    IEnumShellItems* items = nullptr;
    if (SUCCEEDED(folder->BindToHandler(nullptr, BHID_EnumItems, IID_PPV_ARGS(&items)))) {
        IShellItem* it = nullptr;
        while (items->Next(1, &it, nullptr) == S_OK) {
            PWSTR name = nullptr, parsing = nullptr;
            if (SUCCEEDED(it->GetDisplayName(SIGDN_NORMALDISPLAY, &name)) &&
                SUCCEEDED(it->GetDisplayName(SIGDN_PARENTRELATIVEPARSING, &parsing))) {
                App a;
                a.name = name;
                a.lower = Lower(a.name);
                a.parsing = parsing;
                a.big = IconOf(it, bigPx);
                a.small = IconOf(it, smallPx);
                apps.push_back(std::move(a));
            }
            CoTaskMemFree(name);
            CoTaskMemFree(parsing);
            it->Release();
        }
        items->Release();
    }
    folder->Release();
    std::sort(apps.begin(), apps.end(), [](const App& x, const App& y) {
        return CompareStringEx(LOCALE_NAME_USER_DEFAULT, NORM_IGNORECASE, x.name.c_str(), -1,
                               y.name.c_str(), -1, nullptr, nullptr, 0) == CSTR_LESS_THAN;
    });
    return apps;
}

// ------------------------------------------------------------------ the menu

struct Item {  // something on screen that can be clicked
    D2D1_RECT_F rect;
    int kind;  // 0 app, 1 bottom button
    int index;
};

enum Button { BTN_USER, BTN_FILES, BTN_SETTINGS, BTN_POWER, BTN_LOCK, BTN_SIGNOUT, BTN_SLEEP, BTN_RESTART, BTN_SHUTDOWN, BTN_BACK };

static HWND g_wnd;
static std::mutex g_lock;           // guards g_settings for the hook thread and g_pendingApps
static Settings g_settings;
static std::vector<App> g_apps;     // UI thread only
static std::vector<App> g_pendingApps;
static std::atomic<bool> g_reading{false};
static ULONGLONG g_appsReadAt;

static ID2D1Factory* g_d2d;
static IDWriteFactory* g_dw;
static ID2D1HwndRenderTarget* g_rt;
static IDWriteTextFormat *g_fText, *g_fSmall, *g_fHead, *g_fGlyph, *g_fGlyphBig;
static std::vector<std::pair<const Icon*, ID2D1Bitmap*>> g_bitmaps;

static float g_scale = 1.f;
static bool g_open;
static std::wstring g_query;
static int g_sel;           // selected row in the results / all apps
static float g_scroll;      // pixels the content is scrolled by
static float g_contentH;    // height of the scrolled content
static int g_hot = -1;      // the Item under the pointer
static bool g_powerRow;
static bool g_caretOn = true;
static std::vector<Item> g_items;
static std::vector<int> g_results;  // indices into g_apps, the search
static ULONGLONG g_hiddenAt;
static int g_animY, g_animStep;
static RECT g_target;
static std::wstring g_userName;

static float S(float v) { return v * g_scale; }

static void ReleaseBitmaps() {
    for (auto& b : g_bitmaps) b.second->Release();
    g_bitmaps.clear();
}

static void ReleaseTarget() {
    ReleaseBitmaps();
    if (g_rt) { g_rt->Release(); g_rt = nullptr; }
}

static void ReleaseFormats() {
    for (auto** f : {&g_fText, &g_fSmall, &g_fHead, &g_fGlyph, &g_fGlyphBig})
        if (*f) { (*f)->Release(); *f = nullptr; }
}

static IDWriteTextFormat* MakeFormat(PCWSTR family, float size, DWRITE_FONT_WEIGHT weight) {
    IDWriteTextFormat* f = nullptr;
    if (FAILED(g_dw->CreateTextFormat(family, nullptr, weight, DWRITE_FONT_STYLE_NORMAL,
                                      DWRITE_FONT_STRETCH_NORMAL, size, L"", &f)))
        g_dw->CreateTextFormat(L"Segoe UI", nullptr, weight, DWRITE_FONT_STYLE_NORMAL,
                               DWRITE_FONT_STRETCH_NORMAL, size, L"", &f);
    if (f) {
        f->SetWordWrapping(DWRITE_WORD_WRAPPING_NO_WRAP);
        f->SetParagraphAlignment(DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
        DWRITE_TRIMMING trim{DWRITE_TRIMMING_GRANULARITY_CHARACTER, 0, 0};
        IDWriteInlineObject* ellipsis = nullptr;
        if (SUCCEEDED(g_dw->CreateEllipsisTrimmingSign(f, &ellipsis))) {
            f->SetTrimming(&trim, ellipsis);
            ellipsis->Release();
        }
    }
    return f;
}

static bool HasFont(PCWSTR family) {
    IDWriteFontCollection* fc = nullptr;
    if (FAILED(g_dw->GetSystemFontCollection(&fc, FALSE))) return false;
    UINT32 i;
    BOOL exists = FALSE;
    fc->FindFamilyName(family, &i, &exists);
    fc->Release();
    return exists;
}

static void MakeFormats() {
    ReleaseFormats();
    const Settings& s = g_settings;
    float fs = S((float)s.fontSize);
    g_fText = MakeFormat(s.font.c_str(), fs, DWRITE_FONT_WEIGHT_NORMAL);
    g_fSmall = MakeFormat(s.font.c_str(), fs * 0.9f, DWRITE_FONT_WEIGHT_NORMAL);
    g_fHead = MakeFormat(s.font.c_str(), fs, DWRITE_FONT_WEIGHT_SEMI_BOLD);
    PCWSTR glyphs = HasFont(L"Segoe Fluent Icons") ? L"Segoe Fluent Icons" : L"Segoe MDL2 Assets";
    g_fGlyph = MakeFormat(glyphs, fs * 1.15f, DWRITE_FONT_WEIGHT_NORMAL);
    g_fGlyphBig = MakeFormat(glyphs, fs * 1.35f, DWRITE_FONT_WEIGHT_NORMAL);
    if (g_fGlyph) g_fGlyph->SetTextAlignment(DWRITE_TEXT_ALIGNMENT_CENTER);
    if (g_fGlyphBig) g_fGlyphBig->SetTextAlignment(DWRITE_TEXT_ALIGNMENT_CENTER);
}

static ID2D1Bitmap* BitmapOf(const std::shared_ptr<Icon>& icon) {
    if (!icon || !g_rt) return nullptr;
    for (auto& b : g_bitmaps)
        if (b.first == icon.get()) return b.second;
    ID2D1Bitmap* bmp = nullptr;
    D2D1_BITMAP_PROPERTIES props = D2D1::BitmapProperties(
        D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_PREMULTIPLIED));
    if (FAILED(g_rt->CreateBitmap(D2D1::SizeU(icon->w, icon->h), icon->pixels.data(), icon->w * 4, props, &bmp)))
        return nullptr;
    g_bitmaps.push_back({icon.get(), bmp});
    return bmp;
}

static void StartReadingApps() {
    if (g_reading.exchange(true)) return;
    int big = (int)S((float)g_settings.iconSize), small = (int)S((float)g_settings.listIconSize);
    std::thread([big, small] {
        CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
        auto apps = ReadApps(big, small);
        CoUninitialize();
        {
            std::lock_guard<std::mutex> l(g_lock);
            g_pendingApps = std::move(apps);
        }
        g_reading = false;
        if (g_wnd) PostMessage(g_wnd, WM_FRO_APPS, 0, 0);
    }).detach();
}

// ---- searching

static void Search() {
    g_results.clear();
    std::wstring q = Lower(g_query);
    while (!q.empty() && iswspace(q.back())) q.pop_back();
    while (!q.empty() && iswspace(q.front())) q.erase(0, 1);
    if (q.empty()) return;
    std::vector<std::pair<int, int>> scored;  // score, app
    for (int i = 0; i < (int)g_apps.size(); i++) {
        const std::wstring& n = g_apps[i].lower;
        size_t at = n.find(q);
        if (at == std::wstring::npos) continue;
        int score = at == 0 ? 0 : (iswspace(n[at - 1]) || n[at - 1] == L'-' || n[at - 1] == L'(') ? 1 : 2;
        scored.push_back({score, i});
    }
    std::stable_sort(scored.begin(), scored.end(), [](auto& a, auto& b) { return a.first < b.first; });
    for (auto& s : scored) g_results.push_back(s.second);
}

static std::vector<int> PinnedApps() {
    std::vector<int> out;
    for (auto& name : g_settings.pinned) {
        std::wstring l = Lower(name);
        for (int i = 0; i < (int)g_apps.size(); i++)
            if (g_apps[i].lower == l) { out.push_back(i); break; }
    }
    return out;
}

// ---- actions

static void Hide() {
    if (!g_open) return;
    g_open = false;
    g_hiddenAt = GetTickCount64();
    KillTimer(g_wnd, TIMER_ANIM);
    KillTimer(g_wnd, TIMER_CARET);
    ShowWindow(g_wnd, SW_HIDE);
}

static void Launch(int app) {
    if (app < 0 || app >= (int)g_apps.size()) return;
    std::wstring target = L"shell:AppsFolder\\" + g_apps[app].parsing;
    Hide();
    AllowSetForegroundWindow(ASFW_ANY);
    SHELLEXECUTEINFOW sei{sizeof(sei)};
    sei.fMask = SEE_MASK_FLAG_NO_UI;
    sei.lpFile = target.c_str();
    sei.nShow = SW_SHOWNORMAL;
    if (!ShellExecuteExW(&sei)) Wh_Log(L"launch failed: %s (%u)", target.c_str(), GetLastError());
}

static void RunCommand(const std::wstring& cmd) {
    Hide();
    AllowSetForegroundWindow(ASFW_ANY);
    // "notepad x.txt": the program, then what it is given
    int argc = 0;
    PWSTR* argv = CommandLineToArgvW(cmd.c_str(), &argc);
    std::wstring file = cmd, params;
    if (argv && argc > 0) {
        file = argv[0];
        const wchar_t* rest = cmd.c_str();
        if (*rest == L'"') { rest = wcschr(rest + 1, L'"'); rest = rest ? rest + 1 : L""; }
        else { while (*rest && !iswspace(*rest)) rest++; }
        while (*rest && iswspace(*rest)) rest++;
        params = rest;
    }
    if (argv) LocalFree(argv);
    ShellExecuteW(nullptr, nullptr, file.c_str(), params.empty() ? nullptr : params.c_str(), nullptr, SW_SHOWNORMAL);
}

static bool ShutdownPrivilege() {
    HANDLE token;
    if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, &token)) return false;
    TOKEN_PRIVILEGES tp{1};
    LookupPrivilegeValueW(nullptr, L"SeShutdownPrivilege", &tp.Privileges[0].Luid);
    tp.Privileges[0].Attributes = SE_PRIVILEGE_ENABLED;
    BOOL ok = AdjustTokenPrivileges(token, FALSE, &tp, 0, nullptr, nullptr) && GetLastError() == ERROR_SUCCESS;
    CloseHandle(token);
    return ok;
}

static void Press(int button) {
    switch (button) {
        case BTN_POWER: g_powerRow = true; InvalidateRect(g_wnd, nullptr, FALSE); return;
        case BTN_BACK: g_powerRow = false; InvalidateRect(g_wnd, nullptr, FALSE); return;
        case BTN_USER: Hide(); ShellExecuteW(nullptr, nullptr, L"ms-settings:yourinfo", nullptr, nullptr, SW_SHOWNORMAL); return;
        case BTN_SETTINGS: Hide(); ShellExecuteW(nullptr, nullptr, L"ms-settings:", nullptr, nullptr, SW_SHOWNORMAL); return;
        case BTN_FILES: {
            Hide();
            WCHAR path[MAX_PATH];
            ExpandEnvironmentStringsW(L"%LOCALAPPDATA%\\Programs\\FRo Files\\FRoFiles.exe", path, MAX_PATH);
            if (GetFileAttributesW(path) != INVALID_FILE_ATTRIBUTES)
                ShellExecuteW(nullptr, nullptr, path, nullptr, nullptr, SW_SHOWNORMAL);
            else
                ShellExecuteW(nullptr, nullptr, L"explorer.exe", nullptr, nullptr, SW_SHOWNORMAL);
            return;
        }
        case BTN_LOCK: Hide(); LockWorkStation(); return;
        case BTN_SIGNOUT: Hide(); ExitWindowsEx(EWX_LOGOFF, SHTDN_REASON_FLAG_PLANNED); return;
        case BTN_SLEEP: Hide(); SetSuspendState(FALSE, FALSE, FALSE); return;
        case BTN_RESTART: Hide(); ShutdownPrivilege(); ExitWindowsEx(EWX_REBOOT, SHTDN_REASON_FLAG_PLANNED); return;
        case BTN_SHUTDOWN: Hide(); ShutdownPrivilege(); ExitWindowsEx(EWX_SHUTDOWN | EWX_POWEROFF, SHTDN_REASON_FLAG_PLANNED); return;
    }
}

// ---- the window's look

static void ApplyWindowLook() {
    const Settings& s = g_settings;
    DWORD corner = s.corners == Corners::Square ? 1 /*DWMWCP_DONOTROUND*/
                 : s.corners == Corners::Small ? 3 /*DWMWCP_ROUNDSMALL*/ : 2 /*DWMWCP_ROUND*/;
    DwmSetWindowAttribute(g_wnd, 33 /*DWMWA_WINDOW_CORNER_PREFERENCE*/, &corner, sizeof(corner));
    BOOL dark = s.theme != L"light";
    DwmSetWindowAttribute(g_wnd, 20 /*DWMWA_USE_IMMERSIVE_DARK_MODE*/, &dark, sizeof(dark));
    COLORREF border = 0xFFFFFFFE; /*DWMWA_COLOR_NONE*/
    if (!s.colors.noBorder) {
        const D2D1_COLOR_F& b = s.colors.border;
        border = RGB((int)(b.r * 255), (int)(b.g * 255), (int)(b.b * 255));
    }
    DwmSetWindowAttribute(g_wnd, 34 /*DWMWA_BORDER_COLOR*/, &border, sizeof(border));

    DWORD backdrop = s.backdrop == Backdrop::Acrylic ? 3 /*DWMSBT_TRANSIENTWINDOW*/
                   : s.backdrop == Backdrop::Mica ? 2 /*DWMSBT_MAINWINDOW*/ : 1 /*DWMSBT_NONE*/;
    DwmSetWindowAttribute(g_wnd, 38 /*DWMWA_SYSTEMBACKDROP_TYPE*/, &backdrop, sizeof(backdrop));
    MARGINS m = s.backdrop == Backdrop::None ? MARGINS{0, 0, 0, 0} : MARGINS{-1, -1, -1, -1};
    DwmExtendFrameIntoClientArea(g_wnd, &m);

    LONG_PTR ex = GetWindowLongPtrW(g_wnd, GWL_EXSTYLE);
    bool layered = s.backdrop == Backdrop::None && s.opacity < 100;
    if (layered) {
        SetWindowLongPtrW(g_wnd, GWL_EXSTYLE, ex | WS_EX_LAYERED);
        SetLayeredWindowAttributes(g_wnd, 0, (BYTE)(s.opacity * 255 / 100), LWA_ALPHA);
    } else if (ex & WS_EX_LAYERED) {
        SetWindowLongPtrW(g_wnd, GWL_EXSTYLE, ex & ~WS_EX_LAYERED);
    }
    ReleaseTarget();  // the alpha mode may have changed
}

static bool MakeTarget() {
    if (g_rt) return true;
    RECT rc;
    GetClientRect(g_wnd, &rc);
    bool alpha = g_settings.backdrop != Backdrop::None;
    D2D1_RENDER_TARGET_PROPERTIES props = D2D1::RenderTargetProperties(
        D2D1_RENDER_TARGET_TYPE_DEFAULT,
        D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, alpha ? D2D1_ALPHA_MODE_PREMULTIPLIED : D2D1_ALPHA_MODE_IGNORE),
        96.f, 96.f);
    HRESULT hr = g_d2d->CreateHwndRenderTarget(
        props, D2D1::HwndRenderTargetProperties(g_wnd, D2D1::SizeU(rc.right, rc.bottom)), &g_rt);
    return SUCCEEDED(hr);
}

// ---- drawing

static ID2D1SolidColorBrush* Brush(const D2D1_COLOR_F& c) {
    ID2D1SolidColorBrush* b = nullptr;
    g_rt->CreateSolidColorBrush(c, &b);
    return b;
}

static void Text(PCWSTR s, IDWriteTextFormat* f, const D2D1_RECT_F& r, const D2D1_COLOR_F& c) {
    if (!f || !s || !*s) return;
    ID2D1SolidColorBrush* b = Brush(c);
    if (!b) return;
    g_rt->DrawText(s, (UINT32)wcslen(s), f, r, b, D2D1_DRAW_TEXT_OPTIONS_CLIP);
    b->Release();
}

static void Fill(const D2D1_RECT_F& r, const D2D1_COLOR_F& c, float radius) {
    ID2D1SolidColorBrush* b = Brush(c);
    if (!b) return;
    if (radius > 0) g_rt->FillRoundedRectangle(D2D1::RoundedRect(r, radius, radius), b);
    else g_rt->FillRectangle(r, b);
    b->Release();
}

static float Radius() {
    return g_settings.corners == Corners::Square ? 0.f : g_settings.corners == Corners::Small ? S(3) : S(6);
}

static void DrawIcon(const std::shared_ptr<Icon>& icon, const D2D1_RECT_F& r) {
    ID2D1Bitmap* bmp = BitmapOf(icon);
    if (bmp) g_rt->DrawBitmap(bmp, r, 1.f, D2D1_BITMAP_INTERPOLATION_MODE_LINEAR);
}

static void Paint() {
    if (!MakeTarget()) return;
    const Settings& s = g_settings;
    const Colors& c = s.colors;
    g_items.clear();
    g_rt->BeginDraw();
    g_rt->SetTransform(D2D1::Matrix3x2F::Identity());
    D2D1_COLOR_F bg = c.background;
    if (s.backdrop != Backdrop::None) {  // premultiplied: the backdrop shows through what is not opaque
        bg.r *= bg.a; bg.g *= bg.a; bg.b *= bg.a;
        g_rt->Clear(bg);
    } else {
        bg.a = 1.f;
        g_rt->Clear(bg);
    }

    D2D1_SIZE_F size = g_rt->GetSize();
    float pad = S(24), r = Radius();
    float barH = S(60);

    // search box
    D2D1_RECT_F box = {pad, pad, size.width - pad, pad + S(38)};
    Fill(box, c.surface, r);
    Text(L"\xE721", g_fGlyph, {box.left + S(6), box.top, box.left + S(38), box.bottom}, c.subtext);
    D2D1_RECT_F field = {box.left + S(40), box.top, box.right - S(12), box.bottom};
    if (g_query.empty()) {
        Text(s.searchText.c_str(), g_fText, field, c.subtext);
        if (g_caretOn) Fill({field.left, box.top + S(10), field.left + S(1.5f), box.bottom - S(10)}, c.accent, 0);
    } else {
        Text(g_query.c_str(), g_fText, field, c.text);
        if (g_caretOn && g_fText) {
            IDWriteTextLayout* tl = nullptr;
            if (SUCCEEDED(g_dw->CreateTextLayout(g_query.c_str(), (UINT32)g_query.size(), g_fText, 4000, field.bottom - field.top, &tl))) {
                DWRITE_TEXT_METRICS m{};
                tl->GetMetrics(&m);
                float x = std::min(field.left + m.widthIncludingTrailingWhitespace + S(1), field.right);
                Fill({x, box.top + S(10), x + S(1.5f), box.bottom - S(10)}, c.accent, 0);
                tl->Release();
            }
        }
    }

    // the scrolled part, between the search box and the bottom bar
    D2D1_RECT_F area = {0, box.bottom + S(16), size.width, size.height - barH};
    g_rt->PushAxisAlignedClip(area, D2D1_ANTIALIAS_MODE_ALIASED);
    float y = area.top - g_scroll;
    float rowH = S((float)std::max(s.listIconSize + 16, s.fontSize * 3));
    float ls = S((float)s.listIconSize);

    auto row = [&](int app, int index, bool selected) {
        D2D1_RECT_F rr = {pad - S(8), y, size.width - pad + S(8), y + rowH};
        int itemIndex = (int)g_items.size();
        g_items.push_back({rr, 0, app});
        if (rr.bottom > area.top && rr.top < area.bottom) {
            if (selected || g_hot == itemIndex) Fill(rr, c.hover, r);
            if (selected) Fill({rr.left, rr.top + S(10), rr.left + S(3), rr.bottom - S(10)}, c.accent, S(1.5f));
            float iy = rr.top + (rowH - ls) / 2;
            DrawIcon(g_apps[app].small, {rr.left + S(12), iy, rr.left + S(12) + ls, iy + ls});
            Text(g_apps[app].name.c_str(), g_fText, {rr.left + S(24) + ls, rr.top, rr.right - S(12), rr.bottom}, c.text);
        }
        y += rowH;
        (void)index;
    };

    if (!g_query.empty()) {
        Text(L"Best match", g_fHead, {pad, y, size.width - pad, y + S(28)}, c.subtext);
        y += S(32);
        if (g_results.empty()) {
            std::wstring run = L"Run “" + g_query + L"”  (Enter)";
            Text(run.c_str(), g_fText, {pad, y, size.width - pad, y + rowH}, c.text);
            y += rowH;
        }
        for (int i = 0; i < (int)g_results.size(); i++) row(g_results[i], i, i == g_sel);
    } else {
        auto pins = PinnedApps();
        if (!pins.empty()) {
            Text(L"Pinned", g_fHead, {pad, y, size.width - pad, y + S(28)}, c.text);
            y += S(36);
            int cols = s.columns;
            float cellW = (size.width - 2 * pad) / cols;
            float is = S((float)s.iconSize);
            float cellH = is + S(16) + S((float)s.fontSize) * 2.2f;
            for (int i = 0; i < (int)pins.size(); i++) {
                float x = pad + (i % cols) * cellW;
                float cy = y + (i / cols) * cellH;
                D2D1_RECT_F cell = {x + S(2), cy, x + cellW - S(2), cy + cellH - S(4)};
                int itemIndex = (int)g_items.size();
                g_items.push_back({cell, 0, pins[i]});
                if (cell.bottom > area.top && cell.top < area.bottom) {
                    if (g_hot == itemIndex) Fill(cell, c.hover, r);
                    float ix = (cell.left + cell.right - is) / 2;
                    DrawIcon(g_apps[pins[i]].big, {ix, cell.top + S(8), ix + is, cell.top + S(8) + is});
                    IDWriteTextFormat* f = g_fSmall;
                    if (f) f->SetTextAlignment(DWRITE_TEXT_ALIGNMENT_CENTER);
                    Text(g_apps[pins[i]].name.c_str(), f, {cell.left + S(4), cell.top + S(12) + is, cell.right - S(4), cell.bottom}, c.text);
                    if (f) f->SetTextAlignment(DWRITE_TEXT_ALIGNMENT_LEADING);
                }
            }
            y += ((int)pins.size() + cols - 1) / cols * cellH + S(12);
        }
        if (s.showAllApps) {
            Text(L"All apps", g_fHead, {pad, y, size.width - pad, y + S(28)}, c.text);
            y += S(36);
            if (g_apps.empty()) {
                Text(L"Reading the apps…", g_fText, {pad, y, size.width - pad, y + rowH}, c.subtext);
                y += rowH;
            }
            for (int i = 0; i < (int)g_apps.size(); i++) row(i, i, false);
        }
    }
    g_contentH = y + g_scroll - area.top + S(8);
    g_rt->PopAxisAlignedClip();

    // bottom bar
    float top = size.height - barH;
    Fill({0, top, size.width, top + S(1)}, c.border, 0);
    float bh = S(40), by = top + (barH - bh) / 2;
    auto button = [&](int id, PCWSTR glyph, PCWSTR label, float x, float w) {
        D2D1_RECT_F br = {x, by, x + w, by + bh};
        int itemIndex = (int)g_items.size();
        g_items.push_back({br, 1, id});
        if (g_hot == itemIndex) Fill(br, c.hover, r);
        if (label && *label) {
            Text(glyph, g_fGlyph, {br.left + S(4), br.top, br.left + S(36), br.bottom}, c.text);
            Text(label, g_fText, {br.left + S(38), br.top, br.right - S(8), br.bottom}, c.text);
        } else {
            Text(glyph, g_fGlyphBig, br, c.text);
        }
    };
    if (g_powerRow) {
        float x = pad - S(8);
        button(BTN_BACK, L"\xE72B", nullptr, x, bh); x += bh + S(4);
        struct { int id; PCWSTR glyph, label; } rowItems[] = {
            {BTN_LOCK, L"\xE72E", L"Lock"}, {BTN_SIGNOUT, L"\xF3B1", L"Sign out"}, {BTN_SLEEP, L"\xE708", L"Sleep"},
            {BTN_RESTART, L"\xE777", L"Restart"}, {BTN_SHUTDOWN, L"\xE7E8", L"Shut down"}};
        float w = (size.width - x - pad + S(8)) / 5;
        for (auto& b : rowItems) { button(b.id, b.glyph, b.label, x, w - S(4)); x += w; }
    } else {
        if (s.showUserName) button(BTN_USER, L"\xE77B", g_userName.c_str(), pad - S(8), std::min(S(260), size.width / 2));
        float x = size.width - pad + S(8) - bh;
        button(BTN_POWER, L"\xE7E8", nullptr, x, bh); x -= bh + S(4);
        button(BTN_SETTINGS, L"\xE713", nullptr, x, bh); x -= bh + S(4);
        button(BTN_FILES, L"\xE8B7", nullptr, x, bh);
    }

    if (g_rt->EndDraw() == (HRESULT)D2DERR_RECREATE_TARGET) ReleaseTarget();
}

// ---- placement

static float ScaleFor(HMONITOR mon) {
    UINT dx = 96, dy = 96;
    if (FAILED(GetDpiForMonitor(mon, MDT_EFFECTIVE_DPI, &dx, &dy))) dx = 96;
    return dx / 96.f;
}

static void PublishOptions(const struct Settings& s);
static RECT g_startButtonAt;  // where the Start button that asked last is, in screen pixels (empty: unknown); g_lock

static void Place() {
    POINT pt;
    GetCursorPos(&pt);
    RECT button;
    {
        std::lock_guard<std::mutex> l(g_lock);
        button = g_startButtonAt;
    }
    // above the Start button that asked, or that of the main taskbar for the Windows key; the screen of the
    // pointer when no Start button is known
    bool fromButton = button.right > button.left;
    POINT ref = fromButton ? POINT{(button.left + button.right) / 2, (button.top + button.bottom) / 2} : pt;
    HMONITOR mon = MonitorFromPoint(ref, MONITOR_DEFAULTTOPRIMARY);
    MONITORINFO mi{sizeof(mi)};
    GetMonitorInfoW(mon, &mi);
    float old = g_scale;
    g_scale = ScaleFor(mon);
    if (old != g_scale) { MakeFormats(); ReleaseBitmaps(); }

    const Settings& s = g_settings;
    RECT work = mi.rcWork;
    int w = std::min((int)S((float)s.width), (int)(work.right - work.left));
    int h = std::min((int)S((float)s.height), (int)(work.bottom - work.top));
    int m = (int)S((float)s.margin);
    int x;
    if (s.position == Position::Left) {
        x = work.left + m;
    } else if (s.position == Position::Center || !fromButton) {
        x = work.left + (work.right - work.left - w) / 2;
    } else {
        x = ref.x - w / 2;
    }
    x = std::clamp(x, (int)work.left + m, (int)work.right - m - w);
    int y = s.position == Position::Center ? work.top + (work.bottom - work.top - h) / 2 : work.bottom - m - h;
    g_target = {x, y, x + w, y + h};
}

// ---- open, close

static void ForceForeground(HWND w) {
    HWND fg = GetForegroundWindow();
    DWORD fgThread = fg ? GetWindowThreadProcessId(fg, nullptr) : 0, me = GetCurrentThreadId();
    bool attached = fgThread && fgThread != me && AttachThreadInput(fgThread, me, TRUE);
    SetForegroundWindow(w);
    SetFocus(w);
    if (attached) AttachThreadInput(fgThread, me, FALSE);
    if (GetForegroundWindow() != w) SwitchToThisWindow(w, TRUE);
}

static void Open(bool searchOnly) {
    if (GetTickCount64() - g_appsReadAt > 60000 || g_apps.empty()) StartReadingApps();
    g_query.clear();
    g_results.clear();
    g_sel = 0;
    g_scroll = 0;
    g_hot = -1;
    g_powerRow = false;
    (void)searchOnly;
    Place();
    g_open = true;
    int startY = g_target.top;
    if (g_settings.animation && g_settings.position != Position::Center) {
        g_animY = (int)S(24);
        g_animStep = 0;
        startY += g_animY;
        SetTimer(g_wnd, TIMER_ANIM, 10, nullptr);
    }
    SetWindowPos(g_wnd, HWND_TOPMOST, g_target.left, startY, g_target.right - g_target.left,
                 g_target.bottom - g_target.top, SWP_SHOWWINDOW);
    if (g_rt) {
        RECT rc;
        GetClientRect(g_wnd, &rc);
        g_rt->Resize(D2D1::SizeU(rc.right, rc.bottom));
    }
    ForceForeground(g_wnd);
    g_caretOn = true;
    SetTimer(g_wnd, TIMER_CARET, 530, nullptr);
    InvalidateRect(g_wnd, nullptr, FALSE);
}

static void Toggle(bool search) {
    if (g_open) { Hide(); return; }
    // the click on the Start button that just closed it (the menu lost the foreground to the taskbar first)
    if (GetTickCount64() - g_hiddenAt < 350) return;
    Open(search);
}

// ---- input

static int HitTest(POINT p) {
    for (int i = (int)g_items.size() - 1; i >= 0; i--) {
        const auto& r = g_items[i].rect;
        if (p.x >= r.left && p.x < r.right && p.y >= r.top && p.y < r.bottom) return i;
    }
    return -1;
}

static void ScrollBy(float dy) {
    RECT rc;
    GetClientRect(g_wnd, &rc);
    float areaH = rc.bottom - S(60) - (S(24) + S(38) + S(16));
    float maxScroll = std::max(0.f, g_contentH - areaH);
    g_scroll = std::clamp(g_scroll + dy, 0.f, maxScroll);
    InvalidateRect(g_wnd, nullptr, FALSE);
}

static void EnsureSelVisible() {
    // rows are drawn after the "Best match" heading: keep the selected one in view
    float rowH = S((float)std::max(g_settings.listIconSize + 16, g_settings.fontSize * 3));
    float top = S(32) + g_sel * rowH;
    RECT rc;
    GetClientRect(g_wnd, &rc);
    float areaH = rc.bottom - S(60) - (S(24) + S(38) + S(16));
    if (top < g_scroll) g_scroll = top;
    else if (top + rowH > g_scroll + areaH) g_scroll = top + rowH - areaH;
}

static void OnChar(wchar_t ch) {
    if (ch == 8) {  // Backspace
        if (!g_query.empty()) g_query.pop_back();
    } else if (ch == 127 || ch == 0x7F) {  // Ctrl+Backspace: the last word
        while (!g_query.empty() && iswspace(g_query.back())) g_query.pop_back();
        while (!g_query.empty() && !iswspace(g_query.back())) g_query.pop_back();
    } else if (ch >= 32) {
        g_query.push_back(ch);
    } else {
        return;
    }
    g_sel = 0;
    g_scroll = 0;
    g_powerRow = false;
    Search();
    g_caretOn = true;
    InvalidateRect(g_wnd, nullptr, FALSE);
}

static void OnKey(WPARAM vk) {
    switch (vk) {
        case VK_ESCAPE:
            if (!g_query.empty()) { g_query.clear(); g_results.clear(); g_scroll = 0; InvalidateRect(g_wnd, nullptr, FALSE); }
            else if (g_powerRow) { g_powerRow = false; InvalidateRect(g_wnd, nullptr, FALSE); }
            else Hide();
            break;
        case VK_RETURN:
            if (!g_query.empty()) {
                if (!g_results.empty()) Launch(g_results[std::clamp(g_sel, 0, (int)g_results.size() - 1)]);
                else RunCommand(g_query);
            }
            break;
        case VK_DOWN:
            if (!g_results.empty()) { g_sel = std::min(g_sel + 1, (int)g_results.size() - 1); EnsureSelVisible(); InvalidateRect(g_wnd, nullptr, FALSE); }
            else ScrollBy(S(48));
            break;
        case VK_UP:
            if (!g_results.empty()) { g_sel = std::max(g_sel - 1, 0); EnsureSelVisible(); InvalidateRect(g_wnd, nullptr, FALSE); }
            else ScrollBy(-S(48));
            break;
        case VK_NEXT: ScrollBy(S(300)); break;
        case VK_PRIOR: ScrollBy(-S(300)); break;
    }
}

static void UpdateCatchers();
static void SyncCatchers();
static void Snip();

static LRESULT CALLBACK WndProc(HWND w, UINT msg, WPARAM wp, LPARAM lp) {
    switch (msg) {
        case WM_PAINT: {
            PAINTSTRUCT ps;
            BeginPaint(w, &ps);
            Paint();
            EndPaint(w, &ps);
            return 0;
        }
        case WM_ERASEBKGND: return 1;
        case WM_SIZE:
            if (g_rt) g_rt->Resize(D2D1::SizeU(LOWORD(lp), HIWORD(lp)));
            return 0;
        case WM_ACTIVATE:
            if (LOWORD(wp) == WA_INACTIVE) Hide();
            return 0;
        case WM_MOUSEACTIVATE: return MA_ACTIVATE;
        case WM_TIMER:
            if (wp == TIMER_CATCH) { UpdateCatchers(); return 0; }
            if (wp == TIMER_ANIM) {
                g_animStep++;
                // ease out over ~120 ms
                float t = std::min(1.f, g_animStep / 12.f);
                float off = g_animY * (1 - t) * (1 - t);
                SetWindowPos(w, nullptr, g_target.left, g_target.top + (int)off, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                if (t >= 1) KillTimer(w, TIMER_ANIM);
            } else if (wp == TIMER_CARET) {
                g_caretOn = !g_caretOn;
                InvalidateRect(w, nullptr, FALSE);
            }
            return 0;
        case WM_MOUSEMOVE: {
            POINT p{GET_X_LPARAM(lp), GET_Y_LPARAM(lp)};
            int hot = HitTest(p);
            if (hot != g_hot) { g_hot = hot; InvalidateRect(w, nullptr, FALSE); }
            TRACKMOUSEEVENT tme{sizeof(tme), TME_LEAVE, w, 0};
            TrackMouseEvent(&tme);
            return 0;
        }
        case WM_MOUSELEAVE:
            if (g_hot != -1) { g_hot = -1; InvalidateRect(w, nullptr, FALSE); }
            return 0;
        case WM_LBUTTONUP: {
            POINT p{GET_X_LPARAM(lp), GET_Y_LPARAM(lp)};
            int i = HitTest(p);
            if (i >= 0) {
                Item it = g_items[i];
                if (it.kind == 0) Launch(it.index);
                else Press(it.index);
            }
            return 0;
        }
        case WM_MOUSEWHEEL:
            ScrollBy(-GET_WHEEL_DELTA_WPARAM(wp) / 120.f * S(96));
            return 0;
        case WM_CHAR: OnChar((wchar_t)wp); return 0;
        case WM_KEYDOWN: OnKey(wp); return 0;
        case WM_FRO_TOGGLE: Toggle(false); return 0;
        case WM_FRO_SNIP: Hide(); Snip(); return 0;
        case WM_FRO_BUTTONS: SyncCatchers(); return 0;
        case WM_FRO_SEARCH: if (!g_open) Open(true); return 0;
        case WM_FRO_SETTINGS: {
            {
                std::lock_guard<std::mutex> l(g_lock);
                g_settings = LoadSettings();
            }
            PublishOptions(g_settings);
            UpdateCatchers();
            MakeFormats();
            ApplyWindowLook();
            g_appsReadAt = 0;  // the icon sizes may have changed
            StartReadingApps();
            if (g_open) { Place(); SetWindowPos(w, HWND_TOPMOST, g_target.left, g_target.top, g_target.right - g_target.left, g_target.bottom - g_target.top, SWP_NOACTIVATE); }
            InvalidateRect(w, nullptr, FALSE);
            return 0;
        }
        case WM_FRO_APPS: {
            std::vector<App> apps;
            {
                std::lock_guard<std::mutex> l(g_lock);
                apps = std::move(g_pendingApps);
            }
            if (!apps.empty()) {
                ReleaseBitmaps();
                g_apps = std::move(apps);
                g_appsReadAt = GetTickCount64();
                if (!g_query.empty()) Search();
                InvalidateRect(w, nullptr, FALSE);
            }
            return 0;
        }
        case WM_DISPLAYCHANGE:
            if (g_open) Hide();
            return 0;
        case WM_FRO_QUIT:
            DestroyWindow(w);
            return 0;
        case WM_DESTROY:
            PostQuitMessage(0);
            return 0;
    }
    return DefWindowProcW(w, msg, wp, lp);
}

// ------------------------------------------------------------------ the Windows key

static HHOOK g_kbHook, g_mouseHook;
static DWORD g_hookThread;
static bool g_winDown, g_winUsed;
// what the hooks read, kept apart from g_lock so that no key or click waits on the menu
static std::atomic<bool> g_optWinKey{true}, g_optWinS{true}, g_optSnip{true}, g_optStartButton{true}, g_optMouse{false};
static SRWLOCK g_rectLock = SRWLOCK_INIT;
static std::vector<RECT> g_startRects;  // every taskbar's Start button, in screen pixels; g_rectLock
static constexpr UINT WM_HOOK_MOUSE = WM_APP + 40;  // to the hook thread: put the mouse hook on or off

static void PublishOptions(const Settings& s) {
    g_optWinKey = s.winKey;
    g_optWinS = s.winS;
    g_optSnip = s.winShiftS;
    g_optStartButton = s.startButton;
    bool mouse = s.startButton && s.startButtonMouse;
    if (g_optMouse.exchange(mouse) != mouse && g_hookThread) PostThreadMessageW(g_hookThread, WM_HOOK_MOUSE, 0, 0);
}

// One open or close per click: the button may report a click twice (invoked, then its toggle state), or
// flip its state back right after
static std::atomic<ULONGLONG> g_lastButton{0};
static void StartButtonPressed(const RECT& r) {
    ULONGLONG now = GetTickCount64();
    if (now - g_lastButton.load() < 400) return;
    g_lastButton = now;
    {
        std::lock_guard<std::mutex> l(g_lock);
        g_startButtonAt = r;
    }
    PostMessage(g_wnd, WM_FRO_TOGGLE, 0, 0);
}

// An unassigned key, pressed and let go while Win is down: Windows then sees Win used with another key, and
// letting go of Win opens nothing of its own (with Windows' Start menu removed it would show "Critical
// Error"). winUp: the Win key let go, which the hook holds back, is sent after the mask
static void SendMask(DWORD winUp = 0) {
    INPUT in[3]{};
    in[0].type = in[1].type = in[2].type = INPUT_KEYBOARD;
    in[0].ki.wVk = in[1].ki.wVk = 0xE8;
    in[1].ki.dwFlags = KEYEVENTF_KEYUP;
    in[2].ki.wVk = (WORD)winUp;
    in[2].ki.dwFlags = KEYEVENTF_KEYUP | KEYEVENTF_EXTENDEDKEY;
    SendInput(winUp ? 3 : 2, in, sizeof(INPUT));
}
static DWORD g_swallowUp;  // the key whose letting go is held back too, as its press was

static LRESULT CALLBACK KeyboardHook(int code, WPARAM wp, LPARAM lp) {
    if (code == HC_ACTION) {
        auto* k = (KBDLLHOOKSTRUCT*)lp;
        bool down = wp == WM_KEYDOWN || wp == WM_SYSKEYDOWN;
        bool injected = (k->flags & LLKHF_INJECTED) != 0;
        bool isWin = k->vkCode == VK_LWIN || k->vkCode == VK_RWIN;
        bool winKey = g_optWinKey, winS = g_optWinS, snip = g_optSnip;
        if (!injected && !down && g_swallowUp && k->vkCode == g_swallowUp) {
            g_swallowUp = 0;
            return 1;
        }
        if (!injected) {
            if (isWin) {
                if (down) {
                    if (!g_winDown) { g_winDown = true; g_winUsed = false; }
                } else if (g_winDown) {
                    g_winDown = false;
                    if (!g_winUsed && winKey) {
                        SendMask(k->vkCode);
                        PostMessage(g_wnd, WM_FRO_TOGGLE, 0, 0);
                        return 1;
                    }
                }
            } else if (g_winDown && down) {
                g_winUsed = true;  // Win+something: that one's own
                bool shift = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
                bool other = (GetAsyncKeyState(VK_CONTROL) & 0x8000) || (GetAsyncKeyState(VK_MENU) & 0x8000);
                if (k->vkCode == 'S' && !other && (shift ? snip : winS)) {
                    SendMask();
                    g_swallowUp = 'S';
                    PostMessage(g_wnd, shift ? WM_FRO_SNIP : WM_FRO_SEARCH, 0, 0);
                    return 1;
                }
            }
        }
    }
    return CallNextHookEx(g_kbHook, code, wp, lp);
}

static bool g_mouseOnButton;
static LRESULT CALLBACK MouseHook(int code, WPARAM wp, LPARAM lp) {
    if (code == HC_ACTION && (wp == WM_LBUTTONDOWN || wp == WM_LBUTTONUP)) {
        auto* m = (MSLLHOOKSTRUCT*)lp;
        if (!(m->flags & LLMHF_INJECTED)) {
            RECT hit{};
            bool on = false;
            AcquireSRWLockShared(&g_rectLock);
            for (const RECT& r : g_startRects)
                if (PtInRect(&r, m->pt)) { hit = r; on = true; break; }
            ReleaseSRWLockShared(&g_rectLock);
            if (wp == WM_LBUTTONDOWN && on) { g_mouseOnButton = true; return 1; }
            if (wp == WM_LBUTTONUP && g_mouseOnButton) {
                g_mouseOnButton = false;
                if (on) {
                    g_lastButton = 0;
                    StartButtonPressed(hit);
                }
                return 1;
            }
        }
    }
    return CallNextHookEx(g_mouseHook, code, wp, lp);
}

// ------------------------------------------------------------------ the Start button

// The taskbar's Start button is a XAML button inside Explorer: it raises the UI Automation "invoked" event
// when clicked, Windows' own Start menu there or not. Listening to that event takes no mouse hook, so
// nothing is added to the path of the mouse (games).
struct InvokeHandler : IUIAutomationEventHandler, IUIAutomationPropertyChangedEventHandler {
    LONG refs = 1;
    virtual ~InvokeHandler() = default;
    ULONG STDMETHODCALLTYPE AddRef() override { return InterlockedIncrement(&refs); }
    ULONG STDMETHODCALLTYPE Release() override {
        LONG r = InterlockedDecrement(&refs);
        if (!r) delete this;
        return r;
    }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid, void** out) override {
        if (iid == __uuidof(IUnknown) || iid == __uuidof(IUIAutomationEventHandler)) {
            *out = static_cast<IUIAutomationEventHandler*>(this);
            AddRef();
            return S_OK;
        }
        if (iid == __uuidof(IUIAutomationPropertyChangedEventHandler)) {
            *out = static_cast<IUIAutomationPropertyChangedEventHandler*>(this);
            AddRef();
            return S_OK;
        }
        *out = nullptr;
        return E_NOINTERFACE;
    }
    void Pressed(IUIAutomationElement* sender) {
        // with the mouse hook on, the click never reaches the button; a report now is from elsewhere
        if (!g_optStartButton || g_optMouse) return;
        RECT r{};
        if (sender) sender->get_CurrentBoundingRectangle(&r);
        StartButtonPressed(r);
    }
    HRESULT STDMETHODCALLTYPE HandleAutomationEvent(IUIAutomationElement* sender, EVENTID) override {
        Pressed(sender);
        return S_OK;
    }
    // Windows 11's Start button is a toggle button: a click changes its toggle state
    HRESULT STDMETHODCALLTYPE HandlePropertyChangedEvent(IUIAutomationElement* sender, PROPERTYID, VARIANT) override {
        Pressed(sender);
        return S_OK;
    }
};

static std::atomic<bool> g_stopUia{false};

// A Start button: its taskbar and where it is on it, so that it follows the taskbar (moved, hidden)
struct StartButton {
    HWND tray;
    RECT rel;
};
static std::vector<StartButton> g_found;  // g_rectLock

static void UiaThread() {
    SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    IUIAutomation* uia = nullptr;
    if (FAILED(CoCreateInstance(__uuidof(CUIAutomation), nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&uia)))) {
        Wh_Log(L"UI Automation is not available");
        CoUninitialize();
        return;
    }
    auto* handler = new InvokeHandler();
    std::vector<HWND> watched;
    std::vector<IUIAutomationElement*> buttons;
    std::vector<HWND> buttonTrays;
    auto unwatch = [&] {
        uia->RemoveAllEventHandlers();
        for (auto* b : buttons) b->Release();
        buttons.clear();
        buttonTrays.clear();
        watched.clear();
    };
    while (!g_stopUia) {
        // the taskbars now (Explorer restarted, a screen added): watch their Start buttons again when they changed
        std::vector<HWND> trays;
        if (HWND t = FindWindowW(L"Shell_TrayWnd", nullptr)) trays.push_back(t);
        for (HWND t = nullptr; (t = FindWindowExW(nullptr, t, L"Shell_SecondaryTrayWnd", nullptr));) trays.push_back(t);
        if (trays != watched) {
            unwatch();
            VARIANT id;
            id.vt = VT_BSTR;
            id.bstrVal = SysAllocString(L"StartButton");
            IUIAutomationCondition* cond = nullptr;
            uia->CreatePropertyCondition(UIA_AutomationIdPropertyId, id, &cond);
            SysFreeString(id.bstrVal);
            for (HWND t : trays) {
                IUIAutomationElement* root = nullptr;
                if (FAILED(uia->ElementFromHandle(t, &root)) || !root) continue;
                IUIAutomationElement* button = nullptr;
                if (cond) root->FindFirst(TreeScope_Descendants, cond, &button);
                root->Release();
                if (!button) continue;
                bool invoked = SUCCEEDED(uia->AddAutomationEventHandler(UIA_Invoke_InvokedEventId, button,
                                                                        TreeScope_Element, nullptr, handler));
                PROPERTYID toggle = UIA_ToggleToggleStatePropertyId;
                bool toggled = SUCCEEDED(uia->AddPropertyChangedEventHandlerNativeArray(
                    button, TreeScope_Element, nullptr, handler, &toggle, 1));
                buttons.push_back(button);
                buttonTrays.push_back(t);
                (void)invoked; (void)toggled;
            }
            if (cond) cond->Release();
            watched = trays;
            Wh_Log(L"watching %d Start button(s)", (int)buttons.size());
        }
        // where the buttons are on their taskbars now (a taskbar resized, its icons centered or not)
        std::vector<StartButton> found;
        for (size_t i = 0; i < buttons.size(); i++) {
            RECT r{}, tr{};
            if (SUCCEEDED(buttons[i]->get_CurrentBoundingRectangle(&r)) && r.right > r.left &&
                GetWindowRect(buttonTrays[i], &tr)) {
                OffsetRect(&r, -tr.left, -tr.top);
                found.push_back({buttonTrays[i], r});
            }
        }
        bool changed;
        AcquireSRWLockExclusive(&g_rectLock);
        changed = found.size() != g_found.size() ||
                  !std::equal(found.begin(), found.end(), g_found.begin(), [](const StartButton& a, const StartButton& b) {
                      return a.tray == b.tray && EqualRect(&a.rel, &b.rel);
                  });
        if (changed) g_found = std::move(found);
        ReleaseSRWLockExclusive(&g_rectLock);
        if (changed && g_wnd) PostMessage(g_wnd, WM_FRO_BUTTONS, 0, 0);
        for (int i = 0; i < 50 && !g_stopUia; i++) Sleep(100);
    }
    unwatch();
    handler->Release();
    uia->Release();
    CoUninitialize();
}

// ------------------------------------------------------------------ the Start button catchers

// A window of FRo Start that no one sees, over each Start button: a click there is FRo Start's, and never
// reaches Explorer, which with Windows' Start menu removed shows "Critical Error" for it. It takes no
// mouse hook, so nothing is added to the path of the mouse. It is put away when the taskbar is hidden
// (auto-hide) or a full-screen program covers its screen (games), so that it never takes their clicks.
struct Catcher {
    HWND tray, wnd;
    RECT rel;
};
static std::vector<Catcher> g_catchers;  // the UI thread's
static HWINEVENTHOOK g_fgHook;
static constexpr WCHAR kCatcherClass[] = L"FRoStartButton";

static bool CoversScreen(HWND w, HMONITOR mon) {
    if (!w || !IsWindowVisible(w) || IsIconic(w)) return false;
    WCHAR cls[64];
    GetClassNameW(w, cls, ARRAYSIZE(cls));
    if (!wcscmp(cls, L"Progman") || !wcscmp(cls, L"WorkerW") || !wcscmp(cls, L"Shell_TrayWnd") ||
        !wcscmp(cls, L"Shell_SecondaryTrayWnd") || !wcscmp(cls, L"FRoStart") || !wcscmp(cls, kCatcherClass))
        return false;
    MONITORINFO mi{sizeof(mi)};
    RECT r;
    if (!GetMonitorInfoW(mon, &mi) || !GetWindowRect(w, &r)) return false;
    return r.left <= mi.rcMonitor.left && r.top <= mi.rcMonitor.top && r.right >= mi.rcMonitor.right &&
           r.bottom >= mi.rcMonitor.bottom;
}

static bool IsAbove(HWND a, HWND b) {
    // whether a is above b in the z-order
    for (HWND w = GetWindow(b, GW_HWNDPREV); w; w = GetWindow(w, GW_HWNDPREV))
        if (w == a) return true;
    return false;
}

static void UpdateCatchers() {
    bool on = g_optStartButton && !g_optMouse;
    HWND fg = GetForegroundWindow();
    std::vector<RECT> rects;
    for (auto& c : g_catchers) {
        RECT tr{}, r = c.rel;
        bool show = on && IsWindow(c.tray) && IsWindowVisible(c.tray) && GetWindowRect(c.tray, &tr);
        if (show) {
            OffsetRect(&r, tr.left, tr.top);
            HMONITOR mon = MonitorFromRect(&tr, MONITOR_DEFAULTTONEAREST);
            MONITORINFO mi{sizeof(mi)};
            GetMonitorInfoW(mon, &mi);
            RECT vis;
            // auto-hide: the taskbar slid mostly off its screen
            show = IntersectRect(&vis, &r, &mi.rcMonitor) &&
                   (vis.right - vis.left) * (vis.bottom - vis.top) * 2 >= (r.right - r.left) * (r.bottom - r.top) &&
                   !CoversScreen(fg, mon);
        }
        if (show) {
            rects.push_back(r);
            RECT now;
            GetWindowRect(c.wnd, &now);
            if (!IsWindowVisible(c.wnd) || !EqualRect(&now, &r) || IsAbove(c.tray, c.wnd))
                SetWindowPos(c.wnd, HWND_TOPMOST, r.left, r.top, r.right - r.left, r.bottom - r.top,
                             SWP_NOACTIVATE | SWP_SHOWWINDOW);
        } else if (IsWindowVisible(c.wnd)) {
            ShowWindow(c.wnd, SW_HIDE);
        }
    }
    // the mouse hook, when it is the one on, and the placement go by the same rectangles
    if (g_optMouse) {
        rects.clear();
        for (auto& c : g_catchers) {
            RECT tr{}, r = c.rel;
            if (IsWindow(c.tray) && GetWindowRect(c.tray, &tr)) { OffsetRect(&r, tr.left, tr.top); rects.push_back(r); }
        }
    }
    if (!rects.empty()) {
        std::lock_guard<std::mutex> l(g_lock);
        if (g_startButtonAt.right <= g_startButtonAt.left) g_startButtonAt = rects[0];
    }
    AcquireSRWLockExclusive(&g_rectLock);
    g_startRects = std::move(rects);
    ReleaseSRWLockExclusive(&g_rectLock);
}

static LRESULT CALLBACK CatcherProc(HWND w, UINT msg, WPARAM wp, LPARAM lp) {
    switch (msg) {
        case WM_MOUSEACTIVATE: return MA_NOACTIVATE;
        case WM_NCHITTEST: return HTCLIENT;
        case WM_LBUTTONUP: {
            RECT r;
            GetWindowRect(w, &r);
            g_lastButton = 0;
            StartButtonPressed(r);
            return 0;
        }
        case WM_RBUTTONUP: {
            // the Start button's own right-click menu (Win+X), from Explorer
            INPUT in[4]{};
            for (auto& i : in) i.type = INPUT_KEYBOARD;
            in[0].ki.wVk = VK_LWIN;
            in[1].ki.wVk = 'X';
            in[2].ki.wVk = 'X'; in[2].ki.dwFlags = KEYEVENTF_KEYUP;
            in[3].ki.wVk = VK_LWIN; in[3].ki.dwFlags = KEYEVENTF_KEYUP;
            SendInput(4, in, sizeof(INPUT));
            return 0;
        }
        case WM_PAINT: {
            PAINTSTRUCT ps;
            BeginPaint(w, &ps);
            EndPaint(w, &ps);
            return 0;
        }
    }
    return DefWindowProcW(w, msg, wp, lp);
}

static void CALLBACK ForegroundChanged(HWINEVENTHOOK, DWORD, HWND, LONG, LONG, DWORD, DWORD) {
    UpdateCatchers();
}

static void SyncCatchers() {
    std::vector<StartButton> found;
    AcquireSRWLockShared(&g_rectLock);
    found = g_found;
    ReleaseSRWLockShared(&g_rectLock);
    for (auto& c : g_catchers) DestroyWindow(c.wnd);
    g_catchers.clear();
    for (auto& b : found) {
        HWND w = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE | WS_EX_LAYERED, kCatcherClass,
                                 L"FRo Start", WS_POPUP, 0, 0, 1, 1, nullptr, nullptr, GetModuleHandleW(nullptr), nullptr);
        if (!w) continue;
        SetLayeredWindowAttributes(w, 0, 1, LWA_ALPHA);  // drawn, so it takes clicks; seen by no one
        g_catchers.push_back({b.tray, w, b.rel});
    }
    UpdateCatchers();
}

static void StartCatchers() {
    WNDCLASSEXW wc{sizeof(wc)};
    wc.lpfnWndProc = CatcherProc;
    wc.hInstance = GetModuleHandleW(nullptr);
    wc.hCursor = LoadCursorW(nullptr, MAKEINTRESOURCEW(32512));
    wc.hbrBackground = (HBRUSH)GetStockObject(BLACK_BRUSH);
    wc.lpszClassName = kCatcherClass;
    RegisterClassExW(&wc);
    g_fgHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, nullptr, ForegroundChanged, 0, 0,
                               WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
    SetTimer(g_wnd, TIMER_CATCH, 250, nullptr);
}

static void StopCatchers() {
    if (g_fgHook) UnhookWinEvent(g_fgHook);
    for (auto& c : g_catchers) DestroyWindow(c.wnd);
    g_catchers.clear();
}

// ------------------------------------------------------------------ Win+Shift+S

// The screenshot is FRo Files' own ("FRoFiles.exe --snip"); FRo Start only starts it
static ULONGLONG g_snipAt;
static void Snip() {
    ULONGLONG now = GetTickCount64();
    if (now - g_snipAt < 800) return;
    g_snipAt = now;
    WCHAR local[MAX_PATH], pf[MAX_PATH];
    std::vector<std::wstring> cands;
    if (GetEnvironmentVariableW(L"LOCALAPPDATA", local, MAX_PATH)) cands.push_back(std::wstring(local) + L"\\Programs\\FRo Files\\FRoFiles.exe");
    if (GetEnvironmentVariableW(L"ProgramFiles", pf, MAX_PATH)) cands.push_back(std::wstring(pf) + L"\\FRo Files\\FRoFiles.exe");
    for (auto& exe : cands) {
        if (GetFileAttributesW(exe.c_str()) == INVALID_FILE_ATTRIBUTES) continue;
        AllowSetForegroundWindow(ASFW_ANY);
        SHELLEXECUTEINFOW sei{sizeof(sei)};
        sei.fMask = SEE_MASK_FLAG_NO_UI;
        sei.lpFile = exe.c_str();
        sei.lpParameters = L"--snip";
        sei.nShow = SW_SHOWNORMAL;
        if (!ShellExecuteExW(&sei)) Wh_Log(L"screenshot: %u", GetLastError());
        return;
    }
    Wh_Log(L"screenshot: FRo Files is not installed");
}

// ------------------------------------------------------------------ the process

static std::thread g_uia, g_hook;

// The keyboard hook on a thread that does nothing else, so a slow paint never holds a key back
static void HookThread() {
    g_hookThread = GetCurrentThreadId();
    g_kbHook = SetWindowsHookExW(WH_KEYBOARD_LL, KeyboardHook, GetModuleHandleW(nullptr), 0);
    if (!g_kbHook) Wh_Log(L"no keyboard hook (%u)", GetLastError());
    auto mouse = [] {
        bool want = g_optMouse;
        if (want && !g_mouseHook) {
            g_mouseHook = SetWindowsHookExW(WH_MOUSE_LL, MouseHook, GetModuleHandleW(nullptr), 0);
            if (!g_mouseHook) Wh_Log(L"no mouse hook (%u)", GetLastError());
        } else if (!want && g_mouseHook) {
            UnhookWindowsHookEx(g_mouseHook);
            g_mouseHook = nullptr;
        }
    };
    mouse();
    MSG msg;
    while (GetMessageW(&msg, nullptr, 0, 0) > 0)
        if (msg.message == WM_HOOK_MOUSE) mouse();
    if (g_mouseHook) UnhookWindowsHookEx(g_mouseHook);
    if (g_kbHook) UnhookWindowsHookEx(g_kbHook);
}

static void UiThread() {
    SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, &g_d2d);
    DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory), (IUnknown**)&g_dw);

    WCHAR name[256];
    ULONG n = ARRAYSIZE(name);
    if (GetUserNameExW(NameDisplay, name, &n) && *name) g_userName = name;
    else if (GetEnvironmentVariableW(L"USERNAME", name, ARRAYSIZE(name))) g_userName = name;

    WNDCLASSEXW wc{sizeof(wc)};
    wc.lpfnWndProc = WndProc;
    wc.hInstance = GetModuleHandleW(nullptr);
    wc.hCursor = LoadCursorW(nullptr, MAKEINTRESOURCEW(32512) /*IDC_ARROW*/);
    wc.lpszClassName = L"FRoStart";
    RegisterClassExW(&wc);
    g_wnd = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_TOPMOST, L"FRoStart", L"FRo Start", WS_POPUP,
                            0, 0, 10, 10, nullptr, nullptr, wc.hInstance, nullptr);
    if (!g_wnd) { Wh_Log(L"no window (%u)", GetLastError()); return; }
    g_scale = ScaleFor(MonitorFromWindow(g_wnd, MONITOR_DEFAULTTOPRIMARY));
    MakeFormats();
    ApplyWindowLook();
    StartReadingApps();

    StartCatchers();
    g_hook = std::thread(HookThread);
    g_uia = std::thread(UiaThread);

    MSG msg;
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }

    StopCatchers();
    if (g_hookThread) PostThreadMessageW(g_hookThread, WM_QUIT, 0, 0);
    if (g_hook.joinable()) g_hook.join();
    g_stopUia = true;
    if (g_uia.joinable()) g_uia.join();
    ReleaseTarget();
    ReleaseFormats();
    if (g_dw) g_dw->Release();
    if (g_d2d) g_d2d->Release();
    CoUninitialize();
}

// ------------------------------------------------------------------ FRo Mods

// FRo Mods runs this mod in a host process of its own (FRoMods-Mod.exe, named in @include), through
// windhawk_tool_mod.h: WhTool_ModEntryPoint runs there in place of the host's own entry point, and the
// menu lives in it until the mod is turned off.
//
// At sign-in FRo Mods can reach the host only once its entry point already runs: the host then shows
// "Running the mod failed" and waits on that box. FRo Start still starts then: on a thread of its own,
// with the box closed and the host's own exit stopped, so that the process stays for the menu.
static HANDLE g_instance;
static std::atomic<bool> g_entryReached{false}, g_uiStarted{false}, g_quitting{false};
static DWORD g_menuThreadId;

static void Trace(PCWSTR fmt, ...) {
    WCHAR msg[512];
    va_list a;
    va_start(a, fmt);
    _vsnwprintf_s(msg, _TRUNCATE, fmt, a);
    va_end(a);
    Wh_Log(L"%s", msg);
    WCHAR path[MAX_PATH];
    if (!GetEnvironmentVariableW(L"LOCALAPPDATA", path, MAX_PATH)) return;
    std::wstring dir = std::wstring(path) + L"\\FRo";
    CreateDirectoryW(dir.c_str(), nullptr);
    HANDLE f = CreateFileW((dir + L"\\FRo-Start.log").c_str(), FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE,
                           nullptr, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (f == INVALID_HANDLE_VALUE) return;
    SYSTEMTIME t;
    GetLocalTime(&t);
    char line[700];
    int n = snprintf(line, sizeof(line), "%04d-%02d-%02d %02d:%02d:%02d [%lu] %ls\r\n", t.wYear, t.wMonth, t.wDay,
                     t.wHour, t.wMinute, t.wSecond, GetCurrentProcessId(), msg);
    DWORD w;
    if (n > 0) WriteFile(f, line, (DWORD)std::min<int>(n, sizeof(line) - 1), &w, nullptr);
    CloseHandle(f);
}

using RtlExitUserProcess_t = void(NTAPI*)(LONG);
static RtlExitUserProcess_t RtlExitUserProcess_Original;
static void NTAPI RtlExitUserProcess_Hook(LONG status) {
    // the host's own exit, once its box is closed: only its thread ends, the menu stays
    if (!g_quitting && g_uiStarted && GetCurrentThreadId() != g_menuThreadId) {
        Trace(L"the host's exit (%ld) held back: FRo Start stays", status);
        ExitThread(0);
    }
    RtlExitUserProcess_Original(status);
}

static BOOL CALLBACK CloseHostBox(HWND w, LPARAM) {
    DWORD pid;
    GetWindowThreadProcessId(w, &pid);
    WCHAR cls[16];
    if (pid == GetCurrentProcessId() && GetClassNameW(w, cls, ARRAYSIZE(cls)) && !wcscmp(cls, L"#32770")) {
        PostMessageW(w, WM_COMMAND, IDOK, 0);
        Trace(L"the host's box closed");
    }
    return TRUE;
}

static DWORD WINAPI LateStart(LPVOID) {
    // in time, the entry point comes within moments of the mod's start
    for (int i = 0; i < 30 && !g_entryReached; i++) Sleep(100);
    if (g_entryReached || g_uiStarted.exchange(true)) return 0;
    Trace(L"started after the host's entry point: running on a thread of its own");
    g_menuThreadId = GetCurrentThreadId();
    if (auto rtlExit = (void*)GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "RtlExitUserProcess")) {
        Wh_SetFunctionHook(rtlExit, (void*)RtlExitUserProcess_Hook, (void**)&RtlExitUserProcess_Original);
        Wh_ApplyHookOperations();
    }
    std::thread([] {
        for (int i = 0; i < 50 && !g_quitting; i++) {
            EnumWindows(CloseHostBox, 0);
            Sleep(100);
        }
    }).detach();
    UiThread();
    g_quitting = true;
    ExitProcess(0);
}

BOOL WhTool_ModInit() {
    g_instance = CreateMutexW(nullptr, TRUE, L"Local\\FRo.Start");
    if (!g_instance || GetLastError() == ERROR_ALREADY_EXISTS) {
        Trace(L"FRo Start is already running");
        return FALSE;
    }
    g_settings = LoadSettings();
    PublishOptions(g_settings);
    Trace(L"FRo Start loaded");
    return TRUE;
}

void WhTool_ModAfterInit() {
    if (HANDLE t = CreateThread(nullptr, 0, LateStart, nullptr, 0, nullptr)) CloseHandle(t);
}

void WhTool_ModEntryPoint() {
    g_entryReached = true;
    if (g_uiStarted.exchange(true)) {
        // started late after all: the menu is on its thread
        Sleep(INFINITE);
    }
    Trace(L"started from the host's entry point");
    g_menuThreadId = GetCurrentThreadId();
    UiThread();
    g_quitting = true;
}

void WhTool_ModSettingsChanged() {
    if (g_wnd) PostMessage(g_wnd, WM_FRO_SETTINGS, 0, 0);
}

void WhTool_ModUninit() {
    // the menu ends with its window; the process right after (windhawk_tool_mod.h)
    g_quitting = true;
    Trace(L"FRo Start turned off");
    if (g_wnd) PostMessage(g_wnd, WM_FRO_QUIT, 0, 0);
    Sleep(300);
}
