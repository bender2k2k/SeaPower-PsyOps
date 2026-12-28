using System;
using System.Reflection;
using AnchorChain;
using BepInEx.Bootstrap;
using UnityEngine;

namespace PsyOps
{
    [ACPlugin(Plugin.Guid, Plugin.Name, Plugin.Version, null, null)]
    public class AnchorChainEntry : IAnchorChainMod
    {
        public void TriggerEntryPoint()
        {
            Assembly self = typeof(Plugin).Assembly;
            AppDomain.CurrentDomain.AssemblyResolve += (s, a) => new AssemblyName(a.Name).Name == self.GetName().Name ? self : null;
            GameObject host = Chainloader.ManagerObject;
            if (host == null) Debug.LogWarning("[PsyOps] BepInEx manager object not found; not started.");
            else if (Chainloader.PluginInfos.ContainsKey(Plugin.Guid) || host.GetComponent<Plugin>() != null) Debug.LogWarning("[PsyOps] already loaded; keep only one copy.");
            else host.AddComponent<Plugin>();
        }
    }
}
