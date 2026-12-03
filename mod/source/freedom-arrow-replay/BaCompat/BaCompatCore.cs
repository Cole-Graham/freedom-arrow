using System;
using System.Collections.Generic;
using Il2CppBrokenArrow.Client.Ecs.Controllers;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Lobby;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppBrokenArrow.Client.Ecs.GNetwork.RestApi;
using Il2CppBrokenArrow.Client.Ecs.Transports.Systems;
using Il2CppBrokenArrow.Client.Ecs.UI;
using Il2CppBrokenArrow.Client.Ecs.UI.Menu.Profile.Other;
using Il2CppBrokenArrow.MissionEditor.LuaBridge;
using Il2CppBrokenArrow.MissionEditor.Storage;
using Il2CppBrokenArrow.Shared.Ecs;
using Il2CppBrokenArrow.Shared.Ecs.Other;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using Il2CppVContainer;
using Il2CppVContainer.Unity;
using UnityEngine;

namespace BaCompat;

internal static class BaCompatCore
{
	private static LifetimeScope[] _cachedScopes;

	private static long _lastScanTick;

	// types no container had at the last scene scan: no new scan for them for 2 s (key = the il2cpp Type object)
	private static readonly System.Collections.Generic.Dictionary<System.IntPtr, long> _missUntil = new System.Collections.Generic.Dictionary<System.IntPtr, long>();

	// 1.3.0: NetworkLobbyService is not in any container; the live lobby is NetworkLobbySession.Current
	public static NetworkLobbyService CurrentLobby()
	{
		try
		{
			NetworkLobbySession session = GetService(Il2CppType.Of<NetworkLobbySession>())?.TryCast<NetworkLobbySession>();
			NetworkLobbyService lobby = (session == null || session.WasCollected) ? null : session.Current;
			return (lobby == null || lobby.WasCollected) ? null : lobby;
		}
		catch
		{
			return null;
		}
	}

	public static T Get<T>() where T : Il2CppObjectBase
	{
		if (typeof(T) == typeof(NetworkLobbyService))
		{
			return CurrentLobby() as T;
		}
		Il2CppSystem.Object service = GetService(Il2CppType.Of<T>());
		return (service != null) ? service.TryCast<T>() : null;
	}

	private static Il2CppSystem.Object TryResolveFromContainer(IObjectResolver container, Il2CppSystem.Type serviceType)
	{
		if (container == null || serviceType == null)
		{
			return null;
		}
		try
		{
			Il2CppSystem.Object resolved = null;
			if (container.TryResolve(serviceType, out resolved) && resolved != null)
			{
				return resolved;
			}
		}
		catch
		{
		}
		return null;
	}

	private static LifetimeScope[] RefreshScopes(bool force)
	{
		long tickCount = System.Environment.TickCount64;
		long num = (force ? 250 : 1500);
		if (_cachedScopes != null && tickCount - _lastScanTick < num)
		{
			return _cachedScopes;
		}
		_lastScanTick = tickCount;
		try
		{
			Il2CppSystem.Type type = Il2CppType.Of<LifetimeScope>();
			Il2CppReferenceArray<UnityEngine.Object> il2CppReferenceArray = UnityEngine.Object.FindObjectsOfType(type, includeInactive: true);
			if (il2CppReferenceArray == null || il2CppReferenceArray.Length == 0)
			{
				il2CppReferenceArray = Resources.FindObjectsOfTypeAll(type);
			}
			if (il2CppReferenceArray == null || il2CppReferenceArray.Length == 0)
			{
				return _cachedScopes;
			}
			List<LifetimeScope> list = new List<LifetimeScope>();
			List<LifetimeScope> list2 = new List<LifetimeScope>();
			for (int i = 0; i < il2CppReferenceArray.Length; i++)
			{
				UnityEngine.Object obj = il2CppReferenceArray[i];
				if (obj == null || obj.WasCollected)
				{
					continue;
				}
				LifetimeScope lifetimeScope = obj.TryCast<LifetimeScope>();
				if (!(lifetimeScope == null) && !lifetimeScope.WasCollected && lifetimeScope.Container != null)
				{
					if (lifetimeScope.IsRoot)
					{
						list2.Add(lifetimeScope);
					}
					else
					{
						list.Add(lifetimeScope);
					}
				}
			}
			if (list.Count == 0 && list2.Count == 0)
			{
				return _cachedScopes;
			}
			LifetimeScope[] array = new LifetimeScope[list.Count + list2.Count];
			int num2 = 0;
			for (int j = 0; j < list.Count; j++)
			{
				array[num2++] = list[j];
			}
			for (int k = 0; k < list2.Count; k++)
			{
				array[num2++] = list2[k];
			}
			_cachedScopes = array;
			return array;
		}
		catch
		{
			return _cachedScopes;
		}
	}

	private static Il2CppSystem.Object TryResolveFromScopes(LifetimeScope[] scopes, Il2CppSystem.Type serviceType)
	{
		if (scopes == null)
		{
			return null;
		}
		foreach (LifetimeScope lifetimeScope in scopes)
		{
			if (!(lifetimeScope == null) && !lifetimeScope.WasCollected)
			{
				IObjectResolver objectResolver = null;
				try
				{
					objectResolver = lifetimeScope.Container;
				}
				catch
				{
					objectResolver = null;
				}
				Il2CppSystem.Object obj2 = TryResolveFromContainer(objectResolver, serviceType);
				if (obj2 != null)
				{
					return obj2;
				}
			}
		}
		return null;
	}

	private static Il2CppSystem.Object TryStaticFallback(Il2CppSystem.Type serviceType)
	{
		try
		{
			string fullName = serviceType.FullName;
			if (string.IsNullOrEmpty(fullName))
			{
				return null;
			}
			if (string.Equals(fullName, "Il2CppBrokenArrow.Client.Ecs.GNetwork.Authorization.User.NetworkUserService", System.StringComparison.Ordinal))
			{
				return ProfileUtils._networkUserService;
			}
			if (string.Equals(fullName, "Il2CppBrokenArrow.Client.Ecs.GNetwork.Authorization.User.ProfileUserData", System.StringComparison.Ordinal))
			{
				return ScenarioDlcChecker._profileUserData;
			}
			if (string.Equals(fullName, "Il2CppBrokenArrow.Client.Ecs.GNetwork.Authorization.AuthorizationService", System.StringComparison.Ordinal))
			{
				return RestApiConnector.AuthService;
			}
			if (string.Equals(fullName, "Il2CppBrokenArrow.Shared.Ecs.MemoryController.MemoryService", System.StringComparison.Ordinal))
			{
				return ResourcesManager._memoryService ?? IconsLoader._memoryService;
			}
			if (string.Equals(fullName, "Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomService", System.StringComparison.Ordinal))
			{
				return LuaSyncronization._netRoom ?? CreateSupplySystem._networkRoomService ?? AirdropSystem._networkRoom;
			}
			if (string.Equals(fullName, "Il2CppBrokenArrow.Shared.Ecs.DataBaseService", System.StringComparison.Ordinal))
			{
				return ScenarioDlcChecker._dataBaseService ?? DataBaseService._instance;
			}
			if (string.Equals(fullName, "Il2CppBrokenArrow.Client.Ecs.Decks.DeckService", System.StringComparison.Ordinal))
			{
				return ScenarioDlcChecker._deckService;
			}
			if (string.Equals(fullName, "Il2CppBrokenArrow.Client.Ecs.GNetwork.Authorization.GameMarketService", System.StringComparison.Ordinal))
			{
				return ScenarioDlcChecker._gameMarketService;
			}
			if (string.Equals(fullName, "Il2CppBrokenArrow.Client.Ecs.GNetwork.Services.Room.NetworkRoomSession", System.StringComparison.Ordinal))
			{
				return ScenarioDlcChecker._roomSession;
			}
		}
		catch
		{
		}
		return null;
	}

	public static Il2CppSystem.Object GetService(Il2CppSystem.Type serviceType)
	{
		if (serviceType == null)
		{
			return null;
		}
		try
		{
			if (GameController.IsInstanceAlive)
			{
				GameController instance = GameController.Instance;
				if (instance != null && !instance.WasCollected)
				{
					Il2CppSystem.Object obj = TryResolveFromContainer(instance._resolver, serviceType);
					if (obj != null)
					{
						return obj;
					}
				}
			}
		}
		catch
		{
		}
		try
		{
			Il2CppSystem.Object obj3 = TryResolveFromScopes(_cachedScopes, serviceType);
			if (obj3 != null)
			{
				return obj3;
			}
			System.IntPtr key = serviceType.Pointer;
			long now = System.Environment.TickCount64;
			lock (_missUntil)
			{
				if (_missUntil.TryGetValue(key, out long until) && now < until)
				{
					return null; // TryStaticFallback compared "Il2CppBrokenArrow.*" names, which il2cpp types never have: it never matched
				}
			}
			LifetimeScope[] before = _cachedScopes;
			LifetimeScope[] scopes = RefreshScopes(force: true);
			Il2CppSystem.Object obj4 = (scopes == before) ? null : TryResolveFromScopes(scopes, serviceType);
			lock (_missUntil)
			{
				if (obj4 != null)
				{
					_missUntil.Remove(key);
				}
				else
				{
					_missUntil[key] = now + 2000;
				}
			}
			if (obj4 != null)
			{
				return obj4;
			}
		}
		catch
		{
		}
		return null; // TryStaticFallback compared "Il2CppBrokenArrow.*" names, which il2cpp types never have: it never matched
	}
}
