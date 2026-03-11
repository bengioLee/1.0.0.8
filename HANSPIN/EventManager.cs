using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HansAuto
{
    public class HansCncEventArgs : EventArgs
    {
        private String _eventname;
        private Object _userinfo;

        public HansCncEventArgs(String name, Object obj)
        {
            _eventname = name;
            _userinfo = obj;
        }
        public Object UserInfo { get { return _userinfo; } }
        public String EventName { get { return _eventname; } }
    }
    public delegate void HanscncEventHandler(Object sender, HansCncEventArgs args);
    public static class EventManager
    {
        private static Dictionary<string, List<HanscncEventHandler>> _dicEventCallback = new Dictionary<string, List<HanscncEventHandler>>();
        private static Dictionary<string, HanscncEventHandler> _dicEventDelegate = new Dictionary<string, HanscncEventHandler>();
        public static void RegisterEvent(string eventname, HanscncEventHandler callback)
        {
            if (_dicEventDelegate.ContainsKey(eventname))
            {
                //_dicEventDelegate[eventname] -= callback;
                _dicEventDelegate[eventname] += callback;
            }
            else
            {
                _dicEventDelegate.Add(eventname, callback);
            }
        }

        public static void DispatchEvent(string eventname, object sender, HansCncEventArgs args)
        {
            if (_dicEventDelegate.ContainsKey(eventname)) _dicEventDelegate[eventname](sender, args);
        }

        public static void UnRegisterEvent(string eventname, HanscncEventHandler callback)
        {
            if (_dicEventDelegate.ContainsKey(eventname))
            {
                _dicEventDelegate[eventname] -= callback;
            }

        }
    }
}
