using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem.UI;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        InputSystemUIInputModule _captureUi;
        bool _captureUiWasEnabled;
        string _rebindAction;
        string LaunchControls()=> $"{_input.GetBindingLabel(CombatAction.Launch)} launch • {_input.GetBindingLabel(CombatAction.AimLeft)}/{_input.GetBindingLabel(CombatAction.AimRight)} aim • {_input.GetBindingLabel(CombatAction.TiltUp)}/{_input.GetBindingLabel(CombatAction.TiltDown)} tilt";
        string ReplayControls()=> $"{_input.GetBindingLabel(CombatAction.Pause)} pause • {_input.GetBindingLabel(CombatAction.Restart)} restart • {_input.GetBindingLabel(CombatAction.SpeedUp)}/{_input.GetBindingLabel(CombatAction.SpeedDown)} speed • {_input.GetBindingLabel(CombatAction.Return)} back";
        string BattleControls()=> $"{_input.GetBindingLabel(CombatAction.BattleLeft)}/{_input.GetBindingLabel(CombatAction.BattleRight)}/{_input.GetBindingLabel(CombatAction.BattleUp)}/{_input.GetBindingLabel(CombatAction.BattleDown)} steer • steering spends spin energy";
        void ShowInputSettings(string message="")
        {
            var actions=(CombatAction[])Enum.GetValues(typeof(CombatAction));
            Show(ScreenMode.InputSettings,"Keyboard controls","Launch, battle and replay bindings are saved on this device. Tab/Shift+Tab selects live actions; Ctrl+Tab activates. Escape returns to menu; F3 toggles developer telemetry; F11 / Alt+Enter toggle fullscreen.\n"+_input.BindingMigrationNotice+"\n"+message+"\n"+string.Join("\n",actions.Select(a=>$"{a}: {_input.GetBindingLabel(a)}")),
                actions.Select(a=>"Rebind: "+a).Concat(new[]{"Reset keyboard defaults","Settings","Main menu"}).ToArray());
        }
        void BeginInputRebind(string action)
        {
            if(!Enum.TryParse(action.Substring("Rebind: ".Length),out CombatAction binding)||!_input.BeginRebind(binding))return;
            _rebindAction=action;
            _captureUi=FindAnyObjectByType<InputSystemUIInputModule>();
            if(_captureUi){_captureUiWasEnabled=_captureUi.enabled;_captureUi.enabled=false;}
            Show(ScreenMode.InputSettings,"Rebind "+binding,"Release all keys, then press a new key. Escape cancels.\n"+_input.CaptureMessage);
        }
        bool UpdateInputCapture()
        {
            var result=_input.PollCapture();
            if(result==CombatCaptureResult.Idle)
            {
                if(_captureUi){_captureUi.enabled=_captureUiWasEnabled;_captureUi=null;}
                return false;
            }
            if(result==CombatCaptureResult.Accepted||result==CombatCaptureResult.Cancelled)
            {
                ShowInputSettings(_input.CaptureMessage);
                if(_rebindAction!=null)_hud.RestoreMenuActionFocus(_rebindAction);
                _rebindAction=null;
            }
            else if(result==CombatCaptureResult.Rejected)Show(ScreenMode.InputSettings,"Rebind key",_input.CaptureMessage+"\nTry another key, or Escape to cancel.");
            return true;
        }
    }
}
