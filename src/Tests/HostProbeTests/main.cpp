// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

#include "../../Authoring/WinRT.Host/WinRT.Host.Probing.h"
#include <fstream>
#include <iostream>

int wmain(int argc, wchar_t** argv)
{
    if (argc != 2)
    {
        return 1;
    }

    namespace fs = std::filesystem;
    const fs::path root{argv[1]};
    const fs::path directory = root / L"Dotted.Directory";
    fs::create_directories(directory);

    auto touch = [](fs::path const& path) { std::ofstream(path).put('x'); };
    auto check = [](fs::path const& actual, fs::path const& expected)
    {
        if (actual != expected)
        {
            std::wcerr << L"Expected " << expected << L", got " << actual << L"\n";
            std::exit(1);
        }
    };

    touch(root / L"Dotted.dll");
    check(probe_for_target_assembly(directory / L"Unmatched.Host.dll", L"Missing.Class"), {});

    touch(directory / L"TestHost.ProbeByClass.dll");
    check(probe_for_target_assembly(directory / L"Unmatched.Host.dll", L"TestHost.ProbeByClass"),
        directory / L"TestHost.ProbeByClass.dll");

    touch(directory / L"wInRt.dll");
    check(probe_for_target_assembly(directory / L"wInRt.HoSt.dll", L"TestHost.ProbeByClass"),
        directory / L"TestHost.ProbeByClass.dll");

    touch(directory / L"Alpha.Beta.dll");
    touch(directory / L"Alpha.Beta.Server.dll");
    check(probe_for_target_assembly(directory / L"Alpha.Beta.Host.dll", L"TestHost.ProbeByClass"),
        directory / L"Alpha.Beta.Server.dll");

    touch(directory / L"TestHost.Server.dll");
    touch(directory / L"TestHost.dll");
    check(probe_for_target_assembly(directory / L"WinRT.Host.dll", L"TestHost.Unmatched"),
        directory / L"TestHost.Server.dll");

    touch(root / L"Outside.dll");
    for (std::wstring const& name : {
        std::wstring{L"..\\Outside"},
        std::wstring{L"../Outside"},
        (root / L"Outside").wstring(),
        root.root_name().wstring() + L"Outside"})
    {
        check(probe_for_target_assembly(directory / L"WinRT.Host.dll", name), {});
    }
}
