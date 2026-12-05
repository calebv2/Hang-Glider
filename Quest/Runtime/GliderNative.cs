using System;
using System.Linq;
using System.Reflection;
using Il2CppAlta.Impact;
using Il2CppAlta.Networking;
using UnityEngine;

namespace HangGlider;

internal static class GliderNative
{
	internal static PropertyInfo Field(Type type, string name)
	{
		Type type2 = type;
		while (type2 != null)
		{
			PropertyInfo field = type2.GetProperty(name, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (field != null)
			{
				return field;
			}
			type2 = type2.BaseType;
		}
		throw new MissingFieldException(type.FullName, name);
	}

	internal static void Set(object target, string name, object value)
	{
		var property = Field(target.GetType(), name);
		if (value is Array && !property.PropertyType.IsInstanceOfType(value))
		{
			var conversion = property.PropertyType.GetMethod("op_Implicit", new[] { value.GetType() })
			?? throw new InvalidOperationException($"No native array conversion for {property.DeclaringType}.{name}");
			value = conversion.Invoke(null, new[] { value });
		}
		property.SetValue(target, value);
	}

	internal static void Bind(GameObject root)
	{
		if (root == null)
		{
			throw new ArgumentNullException("root");
		}
		ColliderGroup[] componentsInChildren = root.GetComponentsInChildren<ColliderGroup>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].GetChildComponents();
		}
		Pickup[] componentsInChildren2 = root.GetComponentsInChildren<Pickup>(includeInactive: true);
		foreach (Pickup pickup in componentsInChildren2)
		{
			Collider[] componentsInChildren3 = pickup.GetComponentsInChildren<Collider>(includeInactive: true);
			Set(pickup, "childrenColliders", componentsInChildren3);
			pickup.Colliders.Clear();
			Collider[] array = componentsInChildren3;
			foreach (Collider collider in array)
			{
				if (collider != null)
				{
					pickup.Colliders.Add(collider);
				}
			}
			Set(pickup, "rigidbody", pickup.GetComponent<Rigidbody>());
			Set(pickup, "networkRigidbody", pickup.GetComponent<NetworkRigidbody>());
		}
		NetworkEntityBehaviour[] componentsInChildren4 = root.GetComponentsInChildren<NetworkEntityBehaviour>(includeInactive: true);
		foreach (NetworkEntityBehaviour networkEntityBehaviour in componentsInChildren4)
		{
			NetworkEntity component = networkEntityBehaviour.GetComponent<NetworkEntity>();
			if (component == null)
			{
				throw new InvalidOperationException("Glider behaviour has no entity: " + networkEntityBehaviour.GetType().Name);
			}
			Set(networkEntityBehaviour, "entity", component);
		}
		NetworkColliderGroup[] componentsInChildren5 = root.GetComponentsInChildren<NetworkColliderGroup>(includeInactive: true);
		foreach (NetworkColliderGroup networkColliderGroup in componentsInChildren5)
		{
			NetworkEntity component2 = networkColliderGroup.GetComponent<NetworkEntity>();
			if (component2 == null)
			{
				throw new InvalidOperationException("Glider network collider group has no entity: " + networkColliderGroup.name);
			}
			Set(networkColliderGroup, "entity", component2);
		}
		NetworkPrefab[] componentsInChildren6 = root.GetComponentsInChildren<NetworkPrefab>(includeInactive: true);
		foreach (NetworkPrefab networkPrefab in componentsInChildren6)
		{
			NetworkEntity component3 = networkPrefab.GetComponent<NetworkEntity>();
			if (component3 == null)
			{
				throw new InvalidOperationException("Glider network prefab has no entity: " + networkPrefab.name);
			}
			Set(networkPrefab, "entity", component3);
		}
		NetworkRigidbody[] componentsInChildren7 = root.GetComponentsInChildren<NetworkRigidbody>(includeInactive: true);
		foreach (NetworkRigidbody networkRigidbody in componentsInChildren7)
		{
			Set(networkRigidbody, "cachedTransform", networkRigidbody.transform);
			networkRigidbody.UpdateRigidbody();
		}
		NetworkEntity[] componentsInChildren8 = root.GetComponentsInChildren<NetworkEntity>(includeInactive: true);
		foreach (NetworkEntity networkEntity in componentsInChildren8)
		{
			MonoBehaviour[] array2 = (from b in networkEntity.GetComponents<MonoBehaviour>()
				where b != null && b.TryCast<INetworkEntityBehaviour>() != null
				select b).ToArray();
			Set(networkEntity, "networkEntityBehaviours", array2);
			Set(networkEntity, "hasNetworkBehaviours", array2.Length != 0);
			Set(networkEntity, "prefab", networkEntity.GetComponent<NetworkPrefab>());
			Set(networkEntity, "commonPickup", networkEntity.GetComponent<Pickup>());
			Set(networkEntity, "commonInteractable", networkEntity.GetComponent<Interactable>());
			Set(networkEntity, "commonImpactTool", networkEntity.GetComponent<ImpactTool>());
		}
	}
}
