#include "PopupFlow.h"
#include "framework.h"

#include <exception>

std::wstring_view StandardButtonLabel(int result) {
    switch (result) {
    case IDOK: return L"确定";
    case IDCANCEL: return L"取消";
    case IDYES: return L"是";
    case IDNO: return L"否";
    case IDABORT: return L"中止";
    case IDRETRY: return L"重试";
    case IDIGNORE: return L"忽略";
    case IDTRYAGAIN: return L"再试一次";
    case IDCONTINUE: return L"继续";
    default: return {};
    }
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    try {
        RunFlow();
        return 0;
    } catch (const std::exception& error) {
        ::MessageBoxA(nullptr, error.what(), "Popup flow error", MB_OK | MB_ICONERROR);
    } catch (...) {
        ::MessageBoxW(nullptr, L"运行 C++ 弹窗流程失败。", L"ErrorReportMain", MB_OK | MB_ICONERROR);
    }
    return 1;
}
