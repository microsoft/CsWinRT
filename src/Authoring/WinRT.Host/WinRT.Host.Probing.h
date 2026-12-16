// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

#pragma once

#include <windows.h>
#include <algorithm>
#include <filesystem>
#include <string>
#include <string_view>
#include <vector>

inline bool probe_for_target_file_with_suffix(
    std::filesystem::path const& host_path,
    std::wstring const& target_file,
    wchar_t const* suffix,
    std::vector<std::filesystem::path>& probe_paths,
    std::filesystem::path& target_path)
{
    auto probe_path = host_path / (target_file + suffix);
    if (std::find(probe_paths.begin(), probe_paths.end(), probe_path)
        != probe_paths.end())
    {
        return false;
    }

    if (std::filesystem::exists(probe_path))
    {
        target_path = std::move(probe_path);
        return true;
    }

    probe_paths.emplace_back(std::move(probe_path));
    return false;
}

inline std::filesystem::path probe_for_target_file(
    std::filesystem::path const& host_path,
    std::wstring_view target_file,
    std::vector<std::filesystem::path>& probe_paths)
{
    const std::filesystem::path target_file_path{target_file};
    if (target_file_path.has_root_path() || target_file_path.has_parent_path())
    {
        return {};
    }

    std::wstring candidate{target_file};

    while (!candidate.empty())
    {
        std::filesystem::path target_path;
        if (probe_for_target_file_with_suffix(
                host_path, candidate, L".Server.dll", probe_paths, target_path)
            || probe_for_target_file_with_suffix(
                host_path, candidate, L".dll", probe_paths, target_path))
        {
            return target_path;
        }

        const auto count = candidate.rfind('.');
        if (count == std::wstring::npos)
        {
            return {};
        }
        candidate.resize(count);
    }

    return {};
}

inline std::filesystem::path probe_for_target_assembly(
    std::filesystem::path const& host_module,
    std::wstring_view class_id)
{
    const auto host_file = host_module.filename();
    const auto host_path = host_module.parent_path();

    std::vector<std::filesystem::path> probe_paths;

    // Probe for target assembly by host name, if renamed (most common)
    if (::CompareStringOrdinal(
        host_file.c_str(), -1, L"WinRT.Host.dll", -1, TRUE) != CSTR_EQUAL)
    {
        probe_paths.push_back(host_module);
        auto const target_file = host_file.stem().wstring();
        if (auto target_path = probe_for_target_file(host_path, target_file, probe_paths);
            !target_path.empty())
        {
            return target_path;
        }
    }

    // Probe for target assembly by runtime class name (less common)
    return probe_for_target_file(host_path, class_id, probe_paths);
}
