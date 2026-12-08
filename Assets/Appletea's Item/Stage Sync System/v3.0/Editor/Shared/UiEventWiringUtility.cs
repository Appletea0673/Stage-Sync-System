using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VRC.SDK3.Components;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// UI コンポーネント（Button / Toggle / Slider / Scrollbar / EventTrigger / VRCUrlInputField）から
    /// UdonBehaviour.SendCustomEvent への永続イベント結線ユーティリティ。
    /// </summary>
    public static class UiEventWiringUtility
    {
        public static void EnsurePersistentSendCustomEvent(SerializedObject so, string callsPath, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (so == null || targetUdon == null || string.IsNullOrEmpty(eventName)) return;
            SerializedProperty callsProp = so.FindProperty(callsPath);
            if (callsProp == null || !callsProp.isArray) return;

            for (int i = 0; i < callsProp.arraySize; i++)
            {
                SerializedProperty call = callsProp.GetArrayElementAtIndex(i);
                SerializedProperty methodProp = call.FindPropertyRelative("m_MethodName");
                SerializedProperty strArgProp = call.FindPropertyRelative("m_Arguments.m_StringArgument");
                if (methodProp != null && methodProp.stringValue == "SendCustomEvent" &&
                    strArgProp != null && strArgProp.stringValue == eventName)
                {
                    SerializedProperty targetProp = call.FindPropertyRelative("m_Target");
                    if (targetProp != null && targetProp.objectReferenceValue != targetUdon)
                    {
                        targetProp.objectReferenceValue = targetUdon;
                    }
                    return;
                }
            }

            int newIdx = callsProp.arraySize;
            callsProp.InsertArrayElementAtIndex(newIdx);
            SerializedProperty newCall = callsProp.GetArrayElementAtIndex(newIdx);
            newCall.FindPropertyRelative("m_Target").objectReferenceValue = targetUdon;
            newCall.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = typeof(VRC.Udon.UdonBehaviour).AssemblyQualifiedName;
            newCall.FindPropertyRelative("m_MethodName").stringValue = "SendCustomEvent";
            newCall.FindPropertyRelative("m_Mode").intValue = 5; // PersistentListenerMode.String
            newCall.FindPropertyRelative("m_Arguments.m_ObjectArgument").objectReferenceValue = null;
            newCall.FindPropertyRelative("m_Arguments.m_ObjectArgumentAssemblyTypeName").stringValue = "UnityEngine.Object, UnityEngine";
            newCall.FindPropertyRelative("m_Arguments.m_IntArgument").intValue = 0;
            newCall.FindPropertyRelative("m_Arguments.m_FloatArgument").floatValue = 0f;
            newCall.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue = eventName;
            newCall.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue = false;
            newCall.FindPropertyRelative("m_CallState").intValue = 2; // UnityEventCallState.RuntimeOnly
        }

        public static void ConfigureToggleForUdon(Toggle toggle, VRC.Udon.UdonBehaviour targetUdon, string eventName, bool clearGroup = false, bool? interactable = null)
        {
            if (toggle == null || targetUdon == null) return;

            SerializedObject toggleSO = new SerializedObject(toggle);
            toggleSO.Update();

            SerializedProperty groupProp = toggleSO.FindProperty("m_Group");
            if (clearGroup)
            {
                if (groupProp != null && groupProp.objectReferenceValue != null)
                {
                    groupProp.objectReferenceValue = null;
                }
            }
            else if (groupProp != null)
            {
                ToggleGroup tg = groupProp.objectReferenceValue as ToggleGroup;
                if (tg != null)
                {
                    SerializedObject tgSO = new SerializedObject(tg);
                    tgSO.Update();
                    SerializedProperty allowOffProp = tgSO.FindProperty("m_AllowSwitchOff");
                    if (allowOffProp != null && allowOffProp.boolValue)
                    {
                        allowOffProp.boolValue = false;
                        tgSO.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            if (interactable.HasValue)
            {
                SerializedProperty interactableProp = toggleSO.FindProperty("m_Interactable");
                if (interactableProp != null) interactableProp.boolValue = interactable.Value;
            }

            SerializedProperty targetGraphicProp = toggleSO.FindProperty("m_TargetGraphic");
            if (targetGraphicProp != null && targetGraphicProp.objectReferenceValue == null)
            {
                Transform slideBg = toggle.transform.Find("Toggle");
                if (slideBg != null)
                {
                    Graphic g = slideBg.GetComponent<Graphic>();
                    if (g != null) targetGraphicProp.objectReferenceValue = g;
                }
            }

            EnsurePersistentSendCustomEvent(toggleSO, "onValueChanged.m_PersistentCalls.m_Calls", targetUdon, eventName);
            toggleSO.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigureButtonForUdon(Button button, VRC.Udon.UdonBehaviour targetUdon, string eventName, bool? interactable = null)
        {
            if (button == null || targetUdon == null) return;

            SerializedObject btnSO = new SerializedObject(button);
            btnSO.Update();

            if (interactable.HasValue)
            {
                SerializedProperty interactableProp = btnSO.FindProperty("m_Interactable");
                if (interactableProp != null) interactableProp.boolValue = interactable.Value;
            }

            EnsurePersistentSendCustomEvent(btnSO, "m_OnClick.m_PersistentCalls.m_Calls", targetUdon, eventName);
            btnSO.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigureDirectionSWTemplateButton(Button baseBtn, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (baseBtn == null || targetUdon == null) return;

            SerializedObject baseBtnSO = new SerializedObject(baseBtn);
            baseBtnSO.Update();

            SerializedProperty callsProp = baseBtnSO.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            if (callsProp != null && callsProp.isArray)
            {
                callsProp.ClearArray();

                // Call 0: baseBtn.enabled = false (FindSender識別用)
                callsProp.InsertArrayElementAtIndex(0);
                SerializedProperty call0 = callsProp.GetArrayElementAtIndex(0);
                call0.FindPropertyRelative("m_Target").objectReferenceValue = baseBtn;
                call0.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = typeof(Behaviour).AssemblyQualifiedName;
                call0.FindPropertyRelative("m_MethodName").stringValue = "set_enabled";
                call0.FindPropertyRelative("m_Mode").intValue = 6; // PersistentListenerMode.Bool
                call0.FindPropertyRelative("m_Arguments.m_ObjectArgument").objectReferenceValue = null;
                call0.FindPropertyRelative("m_Arguments.m_ObjectArgumentAssemblyTypeName").stringValue = "UnityEngine.Object, UnityEngine";
                call0.FindPropertyRelative("m_Arguments.m_IntArgument").intValue = 0;
                call0.FindPropertyRelative("m_Arguments.m_FloatArgument").floatValue = 0f;
                call0.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue = "";
                call0.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue = false;
                call0.FindPropertyRelative("m_CallState").intValue = 2;

                // Call 1: targetUdon.SendCustomEvent(eventName)
                callsProp.InsertArrayElementAtIndex(1);
                SerializedProperty call1 = callsProp.GetArrayElementAtIndex(1);
                call1.FindPropertyRelative("m_Target").objectReferenceValue = targetUdon;
                call1.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = typeof(VRC.Udon.UdonBehaviour).AssemblyQualifiedName;
                call1.FindPropertyRelative("m_MethodName").stringValue = "SendCustomEvent";
                call1.FindPropertyRelative("m_Mode").intValue = 5; // PersistentListenerMode.String
                call1.FindPropertyRelative("m_Arguments.m_ObjectArgument").objectReferenceValue = null;
                call1.FindPropertyRelative("m_Arguments.m_ObjectArgumentAssemblyTypeName").stringValue = "UnityEngine.Object, UnityEngine";
                call1.FindPropertyRelative("m_Arguments.m_IntArgument").intValue = 0;
                call1.FindPropertyRelative("m_Arguments.m_FloatArgument").floatValue = 0f;
                call1.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue = eventName;
                call1.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue = false;
                call1.FindPropertyRelative("m_CallState").intValue = 2;

                // Call 2: baseBtn.enabled = true
                callsProp.InsertArrayElementAtIndex(2);
                SerializedProperty call2 = callsProp.GetArrayElementAtIndex(2);
                call2.FindPropertyRelative("m_Target").objectReferenceValue = baseBtn;
                call2.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = typeof(Behaviour).AssemblyQualifiedName;
                call2.FindPropertyRelative("m_MethodName").stringValue = "set_enabled";
                call2.FindPropertyRelative("m_Mode").intValue = 6; // PersistentListenerMode.Bool
                call2.FindPropertyRelative("m_Arguments.m_ObjectArgument").objectReferenceValue = null;
                call2.FindPropertyRelative("m_Arguments.m_ObjectArgumentAssemblyTypeName").stringValue = "UnityEngine.Object, UnityEngine";
                call2.FindPropertyRelative("m_Arguments.m_IntArgument").intValue = 0;
                call2.FindPropertyRelative("m_Arguments.m_FloatArgument").floatValue = 0f;
                call2.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue = "";
                call2.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue = true;
                call2.FindPropertyRelative("m_CallState").intValue = 2;
            }

            baseBtnSO.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigureUrlInputForUdon(VRCUrlInputField urlInput, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (urlInput == null || targetUdon == null) return;
            SerializedObject inputSO = new SerializedObject(urlInput);
            inputSO.Update();
            EnsurePersistentSendCustomEvent(inputSO, "m_OnEndEdit.m_PersistentCalls.m_Calls", targetUdon, eventName);
            inputSO.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigureSliderForUdon(Slider slider, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (slider == null || targetUdon == null) return;
            SerializedObject sliderSO = new SerializedObject(slider);
            sliderSO.Update();
            EnsurePersistentSendCustomEvent(sliderSO, "m_OnValueChanged.m_PersistentCalls.m_Calls", targetUdon, eventName);
            sliderSO.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigureScrollbarForUdon(Scrollbar scrollbar, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (scrollbar == null || targetUdon == null) return;
            SerializedObject sbSO = new SerializedObject(scrollbar);
            sbSO.Update();
            EnsurePersistentSendCustomEvent(sbSO, "m_OnValueChanged.m_PersistentCalls.m_Calls", targetUdon, eventName);
            sbSO.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigureEventTriggerForUdon(EventTrigger trigger, EventTriggerType triggerType, VRC.Udon.UdonBehaviour targetUdon, string eventName)
        {
            if (trigger == null || targetUdon == null || string.IsNullOrEmpty(eventName)) return;

            SerializedObject trigSO = new SerializedObject(trigger);
            trigSO.Update();

            SerializedProperty delegatesProp = trigSO.FindProperty("m_Delegates");
            if (delegatesProp == null || !delegatesProp.isArray) return;

            int entryIdx = -1;
            for (int i = 0; i < delegatesProp.arraySize; i++)
            {
                SerializedProperty entry = delegatesProp.GetArrayElementAtIndex(i);
                SerializedProperty idProp = entry.FindPropertyRelative("eventID");
                if (idProp != null && idProp.intValue == (int)triggerType)
                {
                    entryIdx = i;
                    break;
                }
            }

            if (entryIdx < 0)
            {
                entryIdx = delegatesProp.arraySize;
                delegatesProp.InsertArrayElementAtIndex(entryIdx);
                SerializedProperty newEntry = delegatesProp.GetArrayElementAtIndex(entryIdx);
                newEntry.FindPropertyRelative("eventID").intValue = (int)triggerType;
                SerializedProperty calls = newEntry.FindPropertyRelative("callback.m_PersistentCalls.m_Calls");
                if (calls != null && calls.isArray)
                {
                    calls.ClearArray();
                }
            }

            EnsurePersistentSendCustomEvent(
                trigSO,
                $"m_Delegates.Array.data[{entryIdx}].callback.m_PersistentCalls.m_Calls",
                targetUdon,
                eventName
            );
            trigSO.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
