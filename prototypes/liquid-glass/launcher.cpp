#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <objbase.h>
#include <filesystem>
#include <fstream>
#include <string>
#include <stdexcept>

namespace fs = std::filesystem;

static DWORD run(const fs::path &program, const std::wstring &arguments, const fs::path &directory, DWORD flags)
{
    std::wstring command = L"\"" + program.wstring() + L"\" " + arguments;
    STARTUPINFOW info{};
    info.cb = sizeof(info);
    PROCESS_INFORMATION process{};
    if (!CreateProcessW(program.c_str(), command.data(), nullptr, nullptr, FALSE, flags, nullptr,
                        directory.c_str(), &info, &process)) return GetLastError();
    CloseHandle(process.hThread);
    WaitForSingleObject(process.hProcess, INFINITE);
    DWORD result = 1;
    GetExitCodeProcess(process.hProcess, &result);
    CloseHandle(process.hProcess);
    return result;
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, PWSTR arguments, int)
{
    GUID id;
    wchar_t guid[40]{};
    if (FAILED(CoCreateGuid(&id)) || !StringFromGUID2(id, guid, 40)) return 1;
    fs::path directory;
    bool created = false;
    DWORD result = 1;
    try {
        directory = fs::temp_directory_path() / (std::wstring(L"ObserverGlass-") + guid);
        created = fs::create_directory(directory);
        if (!created) throw std::runtime_error("temporary directory");
        HRSRC resource = FindResourceW(instance, MAKEINTRESOURCEW(101), MAKEINTRESOURCEW(10));
        if (!resource) throw std::runtime_error("resource");
        auto data = static_cast<const char *>(LockResource(LoadResource(instance, resource)));
        if (!data) throw std::runtime_error("payload");
        fs::path archive = directory / L"runtime.zip";
        std::ofstream output(archive, std::ios::binary);
        output.write(data, SizeofResource(instance, resource));
        output.close();
        if (!output) throw std::runtime_error("write");
        wchar_t system[MAX_PATH]{};
        if (!GetSystemDirectoryW(system, MAX_PATH)) throw std::runtime_error("system directory");
        if (run(fs::path(system) / L"tar.exe", L"-xf runtime.zip", directory, CREATE_NO_WINDOW) != 0)
            throw std::runtime_error("extract");
        fs::remove(archive);
        result = run(directory / L"LiquidGlassView.exe", arguments, directory, 0);
    } catch (const std::exception &) {
        MessageBoxW(nullptr, L"Observer Glass could not unpack its temporary runtime. Check free space and Windows tar.exe.",
                    L"Observer Glass", MB_ICONERROR);
    }
    if (created) {
        std::error_code ignored;
        fs::remove_all(directory, ignored);
    }
    return static_cast<int>(result);
}
