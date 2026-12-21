using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;

[CustomEditor(typeof(MonoBehaviour), true)]
[CanEditMultipleObjects]
public class CollapsibleGroupDrawer : Editor
{
    private Dictionary<string, bool> foldouts = new Dictionary<string, bool>();

    private class GroupInstance
    {
        public int subgroupOrder;
        public List<SerializedProperty> fields = new List<SerializedProperty>();
    }

    private class GroupData
    {
        public int groupOrder = 0;
        public List<GroupInstance> instances = new List<GroupInstance>();
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        var allFields = GetAllFields(target.GetType());
        var fieldMap = allFields.ToDictionary(f => f.Name, f => f);
        var declaringTypes = GetDeclaringTypes(target.GetType());
        System.Type currentDeclaringType = null;


        var groups = new Dictionary<string, GroupData>();
        var ungrouped = new List<SerializedProperty>();

        string activeGroupName = null;
        int currentSubgroupOrder = 0;

        SerializedProperty prop = serializedObject.GetIterator();
        bool enterChildren = true;

        while (prop.NextVisible(enterChildren))
        {
            enterChildren = false;

            if (!fieldMap.TryGetValue(prop.name, out var field))
            {
                ungrouped.Add(prop.Copy());
                continue;
            }

            declaringTypes.TryGetValue(prop.name, out var declaringType);

            // New class in hierarchy — end any open group
            if (declaringType != currentDeclaringType)
            {
                currentDeclaringType = declaringType;
                activeGroupName = null;
                currentSubgroupOrder = 0;
            }

            var startAttr = field.GetCustomAttribute<CollapsibleGroupAttribute>();
            var endAttr = field.GetCustomAttribute<EndCollapsibleGroupAttribute>();

            if (startAttr != null)
            {
                // Close group if one is still active (user forgot End)
                if (!string.IsNullOrEmpty(activeGroupName))
                    activeGroupName = null;

                activeGroupName = startAttr.groupName;
                currentSubgroupOrder = startAttr.subgroupOrder;

                if (!groups.ContainsKey(activeGroupName))
                    groups[activeGroupName] = new GroupData();

                if (startAttr.groupOrder != 0)
                    groups[activeGroupName].groupOrder = startAttr.groupOrder;

                groups[activeGroupName].instances.Add(new GroupInstance
                {
                    subgroupOrder = currentSubgroupOrder,
                    fields = new List<SerializedProperty> { prop.Copy() }
                });
            }
            else if (endAttr != null)
            {
                activeGroupName = null;
                currentSubgroupOrder = 0;
            }
            else if (!string.IsNullOrEmpty(activeGroupName))
            {
                // Add to active group
                var instanceList = groups[activeGroupName].instances;
                instanceList[instanceList.Count - 1].fields.Add(prop.Copy());
            }
            else
            {
                ungrouped.Add(prop.Copy());
            }
        }

        foreach (var propCopy in ungrouped)
        {
            EditorGUILayout.PropertyField(propCopy, true);
        }

        // Sort and draw groups
        var orderedGroups = groups
            .OrderBy(kvp => kvp.Value.groupOrder) // Sort by groupOrder
            .ToList();

        foreach (var group in orderedGroups)
        {

            string groupName = group.Key;
            var groupData = group.Value;
            //Debug.Log($"{groupName}: {group.Value.groupOrder}");

            if (!foldouts.ContainsKey(groupName))
                foldouts[groupName] = true;

            foldouts[groupName] = EditorGUILayout.Foldout(foldouts[groupName], groupName, true);

            if (foldouts[groupName])
            {
                EditorGUI.indentLevel++;

                foreach (var instance in groupData.instances.OrderBy(i => i.subgroupOrder))
                {
                    foreach (var field in instance.fields)
                    {
                        EditorGUILayout.PropertyField(field, true);
                    }
                }

                EditorGUI.indentLevel--;
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    private static FieldInfo[] GetAllFields(System.Type type)
    {
        List<FieldInfo> fields = new List<FieldInfo>();
        while (type != null && type != typeof(MonoBehaviour))
        {
            fields.AddRange(type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
            type = type.BaseType;
        }
        return fields.ToArray();
    }

    private static Dictionary<string, System.Type> GetDeclaringTypes(System.Type type)
    {
        var dict = new Dictionary<string, System.Type>();
        while (type != null && type != typeof(MonoBehaviour))
        {
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            foreach (var field in fields)
            {
                if (!dict.ContainsKey(field.Name))
                    dict[field.Name] = type;
            }
            type = type.BaseType;
        }
        return dict;
    }
}
