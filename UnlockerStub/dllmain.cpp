// ReSharper disable CppClangTidyMiscUseInternalLinkage
#include <Windows.h>
#include <DbgHelp.h>
#include <ranges>
#include <algorithm>
#include <cmath>
#include <cstring>
#include <iterator>
#include <string>
#include <vector>
#include "Utils.h"
#include "Zydis.h"

#pragma comment(lib, "dbghelp.lib")
#pragma comment(lib, "ntdll.lib")
EXTERN_C NTSTATUS __stdcall LdrAddRefDll(ULONG Flags, PVOID BaseAddress);

uint8_t* FindFunctionStart(uint8_t* addr);

namespace
{
	HMODULE ModuleBase = nullptr;
	int32_t* pFramerate = nullptr;
	HWND GameWindow = nullptr;

	uint8_t* HookHandle = nullptr;
	uint8_t* HookTarget = nullptr;
	uint64_t OriginalBytes = 0;
	uint8_t* ChangeMobileUI = nullptr;

	enum class IPCStatus : int8_t
	{
		None,
		Error,
		Ready
	};

	// Keep this layout in sync with AetherPilot/Service/IpcService.cs (aligned to 8).
	struct __declspec(align(8)) IPCData
	{
		IPCStatus Status;             // 0
		int32_t Framerate;            // 4
		bool PowerSave;               // 8
		bool UseMobileUI;             // 9
		bool PreventPopup;            // 10
		bool DisableVSync;            // 11
		bool RenderScaleEnabled;      // 12
		bool FovEnabled;              // 13
		uint8_t AvailableMask;        // 14, written by the stub
		uint8_t Padding;              // 15
		float RenderScale;            // 16
		float Fov;                    // 20
	};

	IPCData* g_IpcData = nullptr;

	struct InlineHook
	{
		uint8_t* Target = nullptr;
		uint8_t* Trampoline = nullptr;
		uint8_t* NearPage = nullptr;
		size_t StolenLength = 0;
		uint8_t Saved[32]{};
		bool Installed = false;
	};

	InlineHook GetFrameCountHook;
	InlineHook ChangeFovHook;
	InlineHook UpdateInnerTargetHook;

	using GetFrameCountFn = int32_t(__fastcall*)();
	using ChangeFovFn = void(__fastcall*)(void*, float);
	using UpdateInnerTargetFn = void(__fastcall*)(void*, void*);
	using SetSyncCountFn = void(__fastcall*)(int32_t);

	SetSyncCountFn g_SetSyncCount = nullptr;

	constexpr uint8_t AvailablePreventPopup = 1 << 0;
	constexpr uint8_t AvailableDisableVSync = 1 << 1;
	constexpr uint8_t AvailableRenderScale = 1 << 2;
	constexpr uint8_t AvailableFov = 1 << 3;
}

LONG __stdcall VectoredExceptionHandler(PEXCEPTION_POINTERS ExceptionInfo)
{
	const auto exceptionRecord = ExceptionInfo->ExceptionRecord;

	HMODULE hModule = nullptr;
	GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, static_cast<LPCSTR>(exceptionRecord->ExceptionAddress), &hModule);
	
	if (hModule == ModuleBase && 
		(exceptionRecord->ExceptionCode == EXCEPTION_ACCESS_VIOLATION || exceptionRecord->ExceptionCode == EXCEPTION_ILLEGAL_INSTRUCTION || exceptionRecord->ExceptionCode == EXCEPTION_STACK_OVERFLOW))
	{

		MINIDUMP_EXCEPTION_INFORMATION dumpInfo{};
		dumpInfo.ThreadId = GetCurrentThreadId();
		dumpInfo.ExceptionPointers = ExceptionInfo;
		dumpInfo.ClientPointers = TRUE;

		const auto hFile = CreateFileW(L"crashdump.dmp", GENERIC_WRITE, FILE_SHARE_READ, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
		MiniDumpWriteDump(GetCurrentProcess(), GetCurrentProcessId(), hFile, MiniDumpNormal, &dumpInfo, nullptr, nullptr);
		CloseHandle(hFile);

		Utils::ShowError(L"An unhandled exception has occurred, a crash dump has been saved to crashdump.dmp");
		ExitThread(1);
	}

	return EXCEPTION_CONTINUE_SEARCH;
}

namespace
{
	struct ModuleSection
	{
		uint8_t* Data;
		size_t Size;
	};

	std::vector<ModuleSection> GetModuleSections(bool executableOnly)
	{
		std::vector<ModuleSection> result;
		const auto imageBase = reinterpret_cast<uint8_t*>(GetModuleHandleW(nullptr));
		const auto dosHeader = reinterpret_cast<PIMAGE_DOS_HEADER>(imageBase);
		if (!dosHeader || dosHeader->e_magic != IMAGE_DOS_SIGNATURE)
			return result;

		const auto ntHeaders = reinterpret_cast<PIMAGE_NT_HEADERS>(imageBase + dosHeader->e_lfanew);
		if (ntHeaders->Signature != IMAGE_NT_SIGNATURE)
			return result;

		std::span sections{ IMAGE_FIRST_SECTION(ntHeaders), ntHeaders->FileHeader.NumberOfSections };
		for (const auto& section : sections)
		{
			if (executableOnly && !(section.Characteristics & IMAGE_SCN_MEM_EXECUTE))
				continue;

			const auto size = section.Misc.VirtualSize;
			if (size == 0)
				continue;

			result.push_back({ imageBase + section.VirtualAddress, size });
		}
		return result;
	}

	uint8_t* GetImageEnd()
	{
		const auto imageBase = reinterpret_cast<uint8_t*>(GetModuleHandleW(nullptr));
		const auto dosHeader = reinterpret_cast<PIMAGE_DOS_HEADER>(imageBase);
		if (!dosHeader || dosHeader->e_magic != IMAGE_DOS_SIGNATURE)
			return imageBase;
		const auto ntHeaders = reinterpret_cast<PIMAGE_NT_HEADERS>(imageBase + dosHeader->e_lfanew);
		return imageBase + ntHeaders->OptionalHeader.SizeOfImage;
	}

	bool IsInImage(const uint8_t* address)
	{
		const auto base = reinterpret_cast<const uint8_t*>(GetModuleHandleW(nullptr));
		return address >= base && address < GetImageEnd();
	}

	uint8_t* FindPatternInExecutable(const char* pattern, size_t* matchCount = nullptr)
	{
		uint8_t* found = nullptr;
		size_t count = 0;
		for (const auto& section : GetModuleSections(true))
		{
			const auto results = Utils::PatternScanAll({ section.Data, section.Size }, pattern);
			for (const auto result : results)
			{
				++count;
				if (!found)
					found = result;
			}
		}
		if (matchCount)
			*matchCount = count;
		return found;
	}

	bool MatchesPatternAt(const uint8_t* address, const char* pattern)
	{
		size_t index = 0;
		while (*pattern)
		{
			if (*pattern == ' ')
			{
				++pattern;
				continue;
			}
			if (*pattern == '?')
			{
				++index;
				++pattern;
				continue;
			}
			if (pattern[0] == '\0' || pattern[1] == '\0')
				return false;
			const auto hexDigit = [](char c) -> int {
				if (c >= '0' && c <= '9') return c - '0';
				if (c >= 'a' && c <= 'f') return c - 'a' + 10;
				if (c >= 'A' && c <= 'F') return c - 'A' + 10;
				return -1;
			};
			const int hi = hexDigit(pattern[0]);
			const int lo = hexDigit(pattern[1]);
			if (hi < 0 || lo < 0 || address[index] != static_cast<uint8_t>((hi << 4) | lo))
				return false;
			++index;
			pattern += 2;
		}
		return true;
	}

	struct KnownSite
	{
		DWORD Rva;
		const char* Pattern;
	};

	uint8_t* ResolveKnownSite(const KnownSite* sites, size_t count)
	{
		// ModuleBase is the stub DLL (used by the crash handler); known RVAs are relative to the game exe.
		const auto base = reinterpret_cast<uint8_t*>(GetModuleHandleW(nullptr));
		for (size_t i = 0; i < count; ++i)
		{
			const auto address = base + sites[i].Rva;
			if (IsInImage(address) && MatchesPatternAt(address, sites[i].Pattern))
				return address;
		}
		return nullptr;
	}

	uint8_t* FollowRelativeJumps(uint8_t* address)
	{
		for (int i = 0; i < 8 && address && IsInImage(address) && address[0] == 0xE9; ++i)
		{
			const auto disp = *reinterpret_cast<int32_t*>(address + 1);
			const auto next = address + 5 + disp;
			if (!IsInImage(next))
				return nullptr;
			address = next;
		}
		return address;
	}

	struct FrameCountTargets
	{
		uint8_t* Thunk = nullptr;
		uint8_t* Body = nullptr;
	};

	FrameCountTargets FindGetFrameCountTargets()
	{
		// FufuLauncher/Unity's GetFrameCount is a 5-byte jump thunk followed by CC padding, and its
		// real body starts with "mov eax, [rip+disp]" pointing at the same framerate field.
		for (const auto& section : GetModuleSections(true))
		{
			const auto thunks = Utils::PatternScanAll({ section.Data, section.Size }, "E9 ? ? ? ? CC CC CC");
			for (const auto thunk : thunks)
			{
				const auto body = FollowRelativeJumps(thunk);
				if (!body || !IsInImage(body) || !IsInImage(body + 6))
					continue;
				if (body[0] != 0x8B || body[1] != 0x05)
					continue;

				const auto disp = *reinterpret_cast<int32_t*>(body + 2);
				const auto readTarget = body + 6 + disp;
				if (readTarget == reinterpret_cast<uint8_t*>(pFramerate))
					return { thunk, body };
			}
		}

		// Fallback for a build where GetFrameCount is not thunked: find the tiny getter body directly.
		for (const auto& section : GetModuleSections(true))
		{
			const auto candidates = Utils::PatternScanAll({ section.Data, section.Size }, "8B 05 ? ? ? ?");
			for (const auto body : candidates)
			{
				if (!IsInImage(body + 6))
					continue;
				const auto disp = *reinterpret_cast<int32_t*>(body + 2);
				if (body + 6 + disp != reinterpret_cast<uint8_t*>(pFramerate))
					continue;
				const auto start = FindFunctionStart(body);
				if (start && start != body)
					continue;
				if (body > section.Data && body[-1] != 0xCC && body[-1] != 0xC3 && body[-1] != 0x90 && start != body)
					continue;
				return { nullptr, body };
			}
		}

		return {};
	}

	void WriteAbsoluteJumpStub(uint8_t* where, void* destination)
	{
		// FF 25 00 00 00 00 <abs64>
		where[0] = 0xFF;
		where[1] = 0x25;
		*reinterpret_cast<int32_t*>(where + 2) = 0;
		*reinterpret_cast<uint64_t*>(where + 6) = reinterpret_cast<uint64_t>(destination);
	}

	bool InstallEntryHook(InlineHook& hook, uint8_t* target, void* detour)
	{
		if (!target || !detour || hook.Installed || !IsInImage(target))
			return false;

		ZydisDecoder decoder{};
		ZydisDecoderInit(&decoder, ZYDIS_MACHINE_MODE_LONG_64, ZYDIS_STACK_WIDTH_64);

		// First pass: decode enough whole instructions to cover the 5-byte relative jump patch.
		size_t stolenLength = 0;
		uint8_t* cursor = target;
		for (int i = 0; i < 16 && stolenLength < 5; ++i)
		{
			ZydisDecodedInstruction instruction{};
			ZydisDecoderContext context{};
			if (!ZYAN_SUCCESS(ZydisDecoderDecodeInstruction(&decoder, &context, cursor, ZYDIS_MAX_INSTRUCTION_LENGTH, &instruction)))
				return false;
			if (instruction.length == 0 || instruction.meta.branch_type != ZYDIS_BRANCH_TYPE_NONE)
				return false;
			stolenLength += instruction.length;
			cursor += instruction.length;
		}
		if (stolenLength < 5 || stolenLength > sizeof(hook.Saved))
			return false;

		const auto page = Utils::AllocatePage(target, 0x1000, PAGE_EXECUTE_READWRITE);
		if (!page)
			return false;

		// Second pass: copy instructions into the trampoline and relocate RIP-relative memory operands.
		size_t offset = 0;
		cursor = target;
		bool relocationOk = true;
		while (offset < stolenLength)
		{
			ZydisDecodedInstruction instruction{};
			ZydisDecoderContext context{};
			if (!ZYAN_SUCCESS(ZydisDecoderDecodeInstruction(&decoder, &context, cursor, ZYDIS_MAX_INSTRUCTION_LENGTH, &instruction)))
			{
				relocationOk = false;
				break;
			}

			ZydisDecodedOperand operands[ZYDIS_MAX_OPERAND_COUNT]{};
			if (!ZYAN_SUCCESS(ZydisDecoderDecodeOperands(&decoder, &context, &instruction, operands, instruction.operand_count)))
			{
				relocationOk = false;
				break;
			}

			const auto dst = page + offset;
			std::memcpy(dst, cursor, instruction.length);

			for (ZyanU8 opIndex = 0; opIndex < instruction.operand_count; ++opIndex)
			{
				const auto& operand = operands[opIndex];
				if (operand.type != ZYDIS_OPERAND_TYPE_MEMORY || operand.mem.base != ZYDIS_REGISTER_RIP)
					continue;

				ZyanU64 absolute = 0;
				if (!ZYAN_SUCCESS(ZydisCalcAbsoluteAddress(&instruction, &operand, reinterpret_cast<ZyanU64>(cursor), &absolute)) ||
					instruction.raw.disp.size != 32)
				{
					relocationOk = false;
					break;
				}

				const auto newDisp = static_cast<int64_t>(absolute) - static_cast<int64_t>(reinterpret_cast<uintptr_t>(dst) + instruction.length);
				if (newDisp < INT32_MIN || newDisp > INT32_MAX)
				{
					relocationOk = false;
					break;
				}
				*reinterpret_cast<int32_t*>(dst + instruction.raw.disp.offset) = static_cast<int32_t>(newDisp);
			}

			if (!relocationOk)
				break;
			offset += instruction.length;
			cursor += instruction.length;
		}

		if (!relocationOk)
		{
			VirtualFree(page, 0, MEM_RELEASE);
			return false;
		}

		// trampoline tail: jump back to the next untouched instruction
		WriteAbsoluteJumpStub(page + offset, target + stolenLength);

		// detour stub lives later in the same near page so the target's rel32 jump can reach it
		constexpr size_t detourStubOffset = 0x800;
		WriteAbsoluteJumpStub(page + detourStubOffset, detour);

		std::memcpy(hook.Saved, target, stolenLength);
		hook.Target = target;
		hook.StolenLength = stolenLength;
		hook.NearPage = page;
		hook.Trampoline = page;

		DWORD oldProtect = 0;
		if (!VirtualProtect(target, stolenLength, PAGE_EXECUTE_READWRITE, &oldProtect))
		{
			VirtualFree(page, 0, MEM_RELEASE);
			return false;
		}

		const auto rel = reinterpret_cast<int64_t>(page + detourStubOffset) - reinterpret_cast<int64_t>(target + 5);
		if (rel < INT32_MIN || rel > INT32_MAX)
		{
			VirtualProtect(target, stolenLength, oldProtect, &oldProtect);
			VirtualFree(page, 0, MEM_RELEASE);
			return false;
		}

		target[0] = 0xE9;
		*reinterpret_cast<int32_t*>(target + 1) = static_cast<int32_t>(rel);
		for (size_t i = 5; i < stolenLength; ++i)
			target[i] = 0x90;

		VirtualProtect(target, stolenLength, oldProtect, &oldProtect);
		FlushInstructionCache(GetCurrentProcess(), target, stolenLength);
		hook.Installed = true;
		return true;
	}

	bool InstallThunkHook(InlineHook& hook, uint8_t* thunk, void* detour, uint8_t* originalBody)
	{
		if (!thunk || !detour || !originalBody || hook.Installed || !IsInImage(thunk))
			return false;

		const auto page = Utils::AllocatePage(thunk, 0x1000, PAGE_EXECUTE_READWRITE);
		if (!page)
			return false;

		constexpr size_t detourStubOffset = 0x800;
		WriteAbsoluteJumpStub(page + detourStubOffset, detour);

		std::memcpy(hook.Saved, thunk, 5);
		hook.Target = thunk;
		hook.StolenLength = 5;
		hook.NearPage = page;
		hook.Trampoline = originalBody;

		DWORD oldProtect = 0;
		if (!VirtualProtect(thunk, 5, PAGE_EXECUTE_READWRITE, &oldProtect))
		{
			VirtualFree(page, 0, MEM_RELEASE);
			return false;
		}

		const auto rel = reinterpret_cast<int64_t>(page + detourStubOffset) - reinterpret_cast<int64_t>(thunk + 5);
		if (rel < INT32_MIN || rel > INT32_MAX)
		{
			VirtualProtect(thunk, 5, oldProtect, &oldProtect);
			VirtualFree(page, 0, MEM_RELEASE);
			return false;
		}

		thunk[0] = 0xE9;
		*reinterpret_cast<int32_t*>(thunk + 1) = static_cast<int32_t>(rel);
		VirtualProtect(thunk, 5, oldProtect, &oldProtect);
		FlushInstructionCache(GetCurrentProcess(), thunk, 5);
		hook.Installed = true;
		return true;
	}

	int32_t __fastcall HookGetFrameCount()
	{
		const auto original = reinterpret_cast<GetFrameCountFn>(GetFrameCountHook.Trampoline);
		if (!original)
			return 60;

		int32_t frameCount = 60;
		__try
		{
			frameCount = original();
		}
		__except (EXCEPTION_EXECUTE_HANDLER)
		{
			return 60;
		}

		if (!g_IpcData || !g_IpcData->PreventPopup)
			return frameCount;

		// The game only accepts standard frame-rate steps when it validates the setting.
		if (frameCount >= 60)
			return 60;
		if (frameCount >= 45)
			return 45;
		if (frameCount >= 30)
			return 30;
		return frameCount;
	}

	void __fastcall HookChangeFov(void* self, float value)
	{
		if (g_IpcData && g_IpcData->DisableVSync && g_SetSyncCount)
		{
			__try
			{
				g_SetSyncCount(0);
			}
			__except (EXCEPTION_EXECUTE_HANDLER)
			{
			}
		}

		// Keep the zoomed-in aiming camera FOV untouched; only override normal exploration/cutscene values.
		if (g_IpcData && g_IpcData->FovEnabled && value > 30.0f)
		{
			const float targetFov = std::clamp(g_IpcData->Fov, 20.0f, 120.0f);
			value = targetFov;
		}

		const auto original = reinterpret_cast<ChangeFovFn>(ChangeFovHook.Trampoline);
		if (original)
			original(self, value);
	}

	void __fastcall HookUpdateInnerTarget(void* self, void* method)
	{
		if (g_IpcData && g_IpcData->RenderScaleEnabled && self)
		{
			const float scale = std::clamp(g_IpcData->RenderScale, 0.10f, 3.00f);
			__try
			{
				auto base = static_cast<uint8_t*>(self);
				*reinterpret_cast<float*>(base + 0x88) = scale;
				*reinterpret_cast<int64_t*>(base + 0x94) = 0;
				*reinterpret_cast<int64_t*>(base + 0x9C) = 0;
			}
			__except (EXCEPTION_EXECUTE_HANDLER)
			{
			}
		}

		const auto original = reinterpret_cast<UpdateInnerTargetFn>(UpdateInnerTargetHook.Trampoline);
		if (original)
			original(self, method);
	}

	void ResolveGameTweakHooks(IPCData* ipcData)
	{
		uint8_t mask = 0;

		const auto frameCountTargets = FindGetFrameCountTargets();
		bool frameCountHooked = false;
		if (frameCountTargets.Thunk)
			frameCountHooked = InstallThunkHook(GetFrameCountHook, frameCountTargets.Thunk, reinterpret_cast<void*>(&HookGetFrameCount), frameCountTargets.Body);
		else if (frameCountTargets.Body)
			frameCountHooked = InstallEntryHook(GetFrameCountHook, frameCountTargets.Body, reinterpret_cast<void*>(&HookGetFrameCount));

		if (frameCountHooked)
			mask |= AvailablePreventPopup;

		// These functions share their prologue with several unrelated Unity methods, so use the
		// version-specific RVA + full fingerprint first (CN YuanShen / OS GenshinImpact, game 7.3).
		static constexpr KnownSite setSyncSites[] = {
			{ 0x004E46C0, "40 53 48 83 EC 20 8B D9 E8 A3 78 E3 00 8B D3 48 8B C8 48 83 C4 20 5B E9" },
			{ 0x004DB930, "40 53 48 83 EC 20 8B D9 E8 73 84 E3 00 8B D3 48 8B C8 48 83 C4 20 5B E9" },
		};
		g_SetSyncCount = reinterpret_cast<SetSyncCountFn>(ResolveKnownSite(setSyncSites, std::size(setSyncSites)));
		if (!g_SetSyncCount)
		{
			size_t count = 0;
			const auto candidate = FindPatternInExecutable(
				"40 53 48 83 EC 20 8B D9 E8 ? ? ? ? 8B D3 48 8B C8 48 83 C4 20 5B E9", &count);
			if (count == 1)
				g_SetSyncCount = reinterpret_cast<SetSyncCountFn>(candidate);
		}

		static constexpr KnownSite changeFovSites[] = {
			{ 0x01514310, "40 53 48 83 EC 60 0F 29 74 24 50 48 8B D9 0F 28 F1 E8 2A C9 D4 FF 48 85" },
			{ 0x0150C150, "40 53 48 83 EC 60 0F 29 74 24 50 48 8B D9 0F 28 F1 E8 2A C9 D4 FF 48 85" },
		};
		auto changeFov = ResolveKnownSite(changeFovSites, std::size(changeFovSites));
		if (!changeFov)
		{
			size_t count = 0;
			const auto candidate = FindPatternInExecutable(
				"40 53 48 83 EC 60 0F 29 74 24 50 48 8B D9 0F 28 F1 E8 ? ? ? ? 48 85", &count);
			if (count == 1)
				changeFov = candidate;
		}
		if (changeFov && InstallEntryHook(ChangeFovHook, changeFov, reinterpret_cast<void*>(&HookChangeFov)))
		{
			mask |= AvailableFov;
			if (g_SetSyncCount)
				mask |= AvailableDisableVSync;
		}

		static constexpr KnownSite updateInnerTargetSites[] = {
			{ 0x06F193A0, "41 57 41 56 56 57 55 53 48 81 EC C8 00 00 00 44 0F 29 84 24 B0 00 00 00" },
			{ 0x06F17430, "41 57 41 56 56 57 55 53 48 81 EC C8 00 00 00 44 0F 29 84 24 B0 00 00 00" },
		};
		auto updateInnerTarget = ResolveKnownSite(updateInnerTargetSites, std::size(updateInnerTargetSites));
		if (!updateInnerTarget)
		{
			size_t count = 0;
			const auto candidate = FindPatternInExecutable(
				"41 57 41 56 56 57 55 53 48 81 EC C8 00 00 00 44 0F 29 84 24 B0 00 00 00", &count);
			if (count == 1)
				updateInnerTarget = candidate;
		}
		if (updateInnerTarget && InstallEntryHook(UpdateInnerTargetHook, updateInnerTarget, reinterpret_cast<void*>(&HookUpdateInnerTarget)))
			mask |= AvailableRenderScale;

		ipcData->AvailableMask = mask;
	}
}

bool SetupData()
{

	const auto imageBase = reinterpret_cast<uint8_t*>(GetModuleHandleA(nullptr));
	const auto dosHeader = reinterpret_cast<PIMAGE_DOS_HEADER>(imageBase);
	const auto ntHeaders = reinterpret_cast<PIMAGE_NT_HEADERS>(imageBase + dosHeader->e_lfanew);

	std::span sections{ IMAGE_FIRST_SECTION(ntHeaders), ntHeaders->FileHeader.NumberOfSections };
	std::span<uint8_t> il2cppSection{};
	for (const auto& section : sections)
	{
		if (std::string_view(reinterpret_cast<const char*>(section.Name)) == "il2cpp")
		{
			il2cppSection = { imageBase + section.VirtualAddress, section.Misc.VirtualSize };
			break;
		}
	}

	if (il2cppSection.empty())
	{
		Utils::ShowError(L"Failed to find il2cpp section");
		return false;
	}

	const auto patternResults = Utils::PatternScanAll(il2cppSection, "B9 3C 00 00 00 E8");
	auto targetEntry = std::ranges::filter_view(patternResults, [](const auto& result) { 
		const auto rip = result + 5;
		const auto disp = *reinterpret_cast<int32_t*>(rip + 1);
		const auto dest = rip + disp + 5;
		return *dest == 0xE9;
	}) | std::ranges::views::take(1);

	if (targetEntry.empty())
	{
		Utils::ShowError(L"outdated pattern");
		return false;
	}

	auto rip = targetEntry.front() + 5;
	while (rip[0] == 0xE8 || rip[0] == 0xE9)
	{
		const auto disp = *reinterpret_cast<int32_t*>(rip + 1);
		rip += disp + 5;
	}

	const auto disp = *reinterpret_cast<int32_t*>(rip + 2);
	pFramerate = reinterpret_cast<int32_t*>(rip + disp + 6);

	MEMORY_BASIC_INFORMATION mbi{};
	VirtualQuery(pFramerate, &mbi, sizeof(mbi));

	if (mbi.Protect != PAGE_READWRITE &&
		mbi.Protect != PAGE_WRITECOPY &&
		mbi.Protect != PAGE_EXECUTE_READWRITE && 
		mbi.Protect != PAGE_EXECUTE_WRITECOPY)
	{
		wchar_t msg[256]{};
		swprintf_s(msg, L"invalid address\naddress %p is not writable\npage protection: 0x%X", pFramerate, mbi.Protect);

		Utils::ShowError(msg);
		return false;
	}

	return true;
}

HWND GetGameWindow()
{

	EnumWindows([](HWND hwnd, LPARAM lParam) -> BOOL
	{
		char className[256]{};
		const auto cbReturned = GetClassNameA(hwnd, className, sizeof(className));

		DWORD pid = 0;
		GetWindowThreadProcessId(hwnd, &pid);
		if (pid == GetCurrentProcessId() && std::string_view(className, cbReturned) == "UnityWndClass")
		{
			GameWindow = hwnd;
			return FALSE;
		}
		return TRUE;
	}, 0);

	return GameWindow;
}

bool UninstallHook()
{
	DWORD oldProtect = 0;
	VirtualProtect(HookTarget, 8, PAGE_EXECUTE_READWRITE, &oldProtect);
	*reinterpret_cast<uint64_t*>(HookTarget) = OriginalBytes;
	VirtualProtect(HookTarget, 8, oldProtect, &oldProtect);
	FlushInstructionCache((HANDLE)-1, HookTarget, 8);
	return true;
}

void HookProc(void* rcx)
{
	std::vector<uint8_t> zero(0x1000, 0);
	std::vector<uint8_t*> self(0x1000 / sizeof(uint8_t*), zero.data());
	self[0] = nullptr;

	using ChangeMobileUIFn = void(__fastcall*)(uint8_t*);
	reinterpret_cast<ChangeMobileUIFn>(ChangeMobileUI)(reinterpret_cast<uint8_t*>(self.data()));

	UninstallHook();
	reinterpret_cast<decltype(&HookProc)>(HookHandle)(rcx);
	VirtualFree(HookHandle, 0, MEM_RELEASE);
}

uint8_t* FindFunctionStart(uint8_t* addr)
{
	DWORD64 imageBase = 0;
	auto entry = RtlLookupFunctionEntry(reinterpret_cast<DWORD64>(addr), &imageBase, nullptr);
	if (!entry)
		return nullptr;

	for (int depth = 0; depth < 32; depth++)
	{
		const auto unwindInfo = reinterpret_cast<const uint8_t*>(imageBase + entry->UnwindData);
		const uint8_t flags = unwindInfo[0] >> 3;
		if (!(flags & UNW_FLAG_CHAININFO))
			return reinterpret_cast<uint8_t*>(imageBase + entry->BeginAddress);

		const uint8_t countOfCodes = unwindInfo[2];
		entry = reinterpret_cast<PRUNTIME_FUNCTION>(const_cast<uint8_t*>(unwindInfo) + 4 + ((countOfCodes + 1) & ~1) * sizeof(uint16_t));
	}

	return nullptr;
}

bool InstallHook()
{
	const auto imageBase = reinterpret_cast<uint8_t*>(GetModuleHandleA(nullptr));
	const auto dosHeader = reinterpret_cast<PIMAGE_DOS_HEADER>(imageBase);
	const auto ntHeaders = reinterpret_cast<PIMAGE_NT_HEADERS>(imageBase + dosHeader->e_lfanew);

	std::span sections{ IMAGE_FIRST_SECTION(ntHeaders), ntHeaders->FileHeader.NumberOfSections };
	std::span<uint8_t> il2cppSection{};
	for (const auto& section : sections)
	{
		if (std::string_view(reinterpret_cast<const char*>(section.Name)) == "il2cpp")
		{
			il2cppSection = { imageBase + section.VirtualAddress, section.Misc.VirtualSize };
			break;
		}
	}

	if (il2cppSection.empty())
	{
		Utils::ShowError(L"Failed to find il2cpp section");
		return false;
	}

	auto results = Utils::PatternScanAll(il2cppSection, "56 48 83 EC ? 48 89 CE 80 3D ? ? ? ? ? ? ? E8 ? ? ? ? 3B 46 ? 7E");
	if (results.empty()) {
		Utils::ShowError(L"outdated pattern");
		return false;
	}

	uint8_t* target = HookTarget = results.front();

	results = Utils::PatternScanAll(il2cppSection, "48 8B 8E ? ? ? ? 48 85 C9 74 ? E8 ? ? ? ? 48 8B 05 ? ? ? ? 48 8B 88 ? ? ? ? 48 85 C9 74 ? E8 ? ? ? ? 48 85 C0 74 ? C6 80 ? ? ? ? 00 48 89 F1 48 83 C4 28 5F 5E E9");
	if (results.empty())
	{
		Utils::ShowError(L"outdated pattern");
		return false;
	}

	ChangeMobileUI = FindFunctionStart(results.front());
	if (!ChangeMobileUI)
	{
		constexpr uint8_t prologue[] = { 0x56, 0x57, 0x48, 0x83, 0xEC, 0x28, 0x48, 0x89, 0xCE };
		for (uint8_t* p = results.front(); p > results.front() - 0x200 && p > il2cppSection.data(); --p)
		{
			if (std::memcmp(p, prologue, sizeof(prologue)) == 0)
			{
				ChangeMobileUI = p;
				break;
			}
		}
	}

	if (!ChangeMobileUI)
	{
		Utils::ShowError(L"outdated pattern");
		return false;
	}

	HookHandle = Utils::AllocatePage(target, 0x1000, PAGE_EXECUTE_READWRITE);
	if (!HookHandle)
	{
		Utils::ShowWin32Error(L"VirtualAlloc");
		return false;
	}

	ZydisDecoder decoder{};
	ZydisDecoderInit(&decoder, ZYDIS_MACHINE_MODE_LONG_64, ZYDIS_STACK_WIDTH_64);

	ZydisDecodedInstruction instruction{};
	ZydisDecoderContext context{};

	int32_t offset = 0;
	for (uint8_t* rip = target; offset < 5; rip += instruction.length)
	{
		auto status = ZydisDecoderDecodeInstruction(&decoder, &context, rip, ZYDIS_MAX_INSTRUCTION_LENGTH, &instruction);
		if (!ZYAN_SUCCESS(status))
		{
			Utils::ShowError(L"Failed to decode instruction for hook");
			return false;
		}

		const auto src = rip;
		const auto dst = HookHandle + (rip - target);
		std::memcpy(dst, src, instruction.length);

		offset += instruction.length;
	}

	uint8_t* jumpBack = target + offset;
	uint8_t* jumpBackProc = HookHandle + offset;
	int32_t jumpBackDisp = static_cast<int32_t>(jumpBack - (jumpBackProc + 5));
	jumpBackProc[0] = 0xE9;
	*reinterpret_cast<int32_t*>(&jumpBackProc[1]) = jumpBackDisp;
	offset += 5;

	uint8_t* trampoline = HookHandle + offset;
	trampoline[0] = 0xFF;
	trampoline[1] = 0x25;
	*reinterpret_cast<int32_t*>(&trampoline[2]) = 0;
	*reinterpret_cast<uint64_t*>(trampoline + 6) = reinterpret_cast<uint64_t>(&HookProc);

	DWORD oldProtect = 0;
	VirtualProtect(target, 8, PAGE_EXECUTE_READWRITE, &oldProtect);
	int32_t trampolineDisp = static_cast<int32_t>(trampoline - (target + 5));
	uint8_t jumpCode[8] = { 0, 0, 0, 0, 0, 0, 0, 0 };
	*reinterpret_cast<uint64_t*>(&jumpCode[0]) = OriginalBytes = *reinterpret_cast<uint64_t*>(target);
	jumpCode[0] = 0xE9;
	*reinterpret_cast<int32_t*>(&jumpCode[1]) = trampolineDisp;
	*reinterpret_cast<uint64_t*>(target) = *reinterpret_cast<uint64_t*>(jumpCode);
	VirtualProtect(target, 8, oldProtect, &oldProtect);

	FlushInstructionCache((HANDLE)-1, target, 5);
	return true;
}

DWORD __stdcall ThreadProc(LPVOID lpParameter)
{
	const auto processName = Utils::GetModulePath(nullptr);
	if (!processName.contains(L"YuanShen.exe") && !processName.contains(L"GenshinImpact.exe"))
		return 0;

	const auto processDirectory = processName.substr(0, processName.find_last_of(L'\\'));
	SetCurrentDirectoryW(processDirectory.c_str());

	LdrAddRefDll(1, lpParameter);
	//AddVectoredExceptionHandler(1, VectoredExceptionHandler);

	constexpr auto szGuid = "Global\\2DE95FDC-6AB7-4593-BFE6-760DD4AB422B";
	const auto hMapFile = HandleGuard(OpenFileMappingA(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, szGuid), CloseHandle);
	if (!hMapFile)
	{
		Utils::ShowWin32Error(L"OpenFileMappingA");
		return 0;
	}

	const auto lpView = MappedMemoryGuard(MapViewOfFile(hMapFile, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, 0), UnmapViewOfFile);
	if (!lpView)
	{
		Utils::ShowWin32Error(L"MapViewOfFile");
		return 0;
	}

	const auto ipcData = static_cast<IPCData*>(lpView.Get());
	g_IpcData = ipcData;

	if (!SetupData())
	{
		ipcData->Status = IPCStatus::Error;
		return 0;
	}

	// Optional game tweaks are resolved separately so a missing signature never breaks FPS unlock.
	ResolveGameTweakHooks(ipcData);
	ipcData->Status = IPCStatus::Ready;

	if (ipcData->UseMobileUI)
	{
		if (!InstallHook())
		{
			Utils::ShowError(L"Failed to set mobile UI");
		}
	}

	while (true)
	{
		int32_t targetFramerate = ipcData->Framerate;

		if (!GameWindow)
			GameWindow = GetGameWindow();

		if (GameWindow && ipcData->PowerSave)
		{
			if (GetForegroundWindow() != GameWindow)
				targetFramerate = 10;
		}

		targetFramerate = std::clamp(targetFramerate, 10, 1000);
		*pFramerate = targetFramerate;
		Sleep(62);
	}

	return 0;
}

BOOL __stdcall DllMain(HINSTANCE hInstance, DWORD fdwReason, LPVOID lpReserved)
{
	ModuleBase = hInstance;

	if (hInstance)
		DisableThreadLibraryCalls(hInstance);

	if (fdwReason == DLL_PROCESS_ATTACH)
	{
		if (const auto hThread = CreateThread(nullptr, 0, ThreadProc, hInstance, 0, nullptr))
			CloseHandle(hThread);
	}

	return TRUE;
}

EXTERN_C __declspec(dllexport) LRESULT __stdcall WndProc(int code, WPARAM wParam, LPARAM lParam)
{
	return CallNextHookEx(nullptr, code, wParam, lParam);
}
