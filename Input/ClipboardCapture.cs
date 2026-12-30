using GameHelper;
using System.Runtime.InteropServices;
using ImGuiNET;

namespace Poe2Market;

public sealed partial class Poe2MarketCore
{
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window,out uint processId);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count,[In] Input[] input,int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputData Data;
    }
    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        // The union must be large enough for MOUSEINPUT even for keyboard events.
        [FieldOffset(0)] public MouseInput Mouse;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Key, Scan;
        public uint Flags, Time;
        public nuint ExtraInfo;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X, Y;
        public uint MouseData, Flags, Time;
        public nuint ExtraInfo;
    }

    private static bool Down(int key)=>GetAsyncKeyState(key)<0;
    private static int CurrentModifiers()=>(Down(0x11)?1:0)|(Down(0x10)?2:0)|(Down(0x12)?4:0);
    private static bool WindowsKeyDown()=>Down(0x5B)||Down(0x5C);
    private bool IsNativeCopy=>preferences.Hotkey==0x43 && preferences.Modifiers==1;
    private bool HotkeyDown()=>!WindowsKeyDown() && Down(preferences.Hotkey) && CurrentModifiers()==preferences.Modifiers;
    private bool OverlayFocused()
    {
        GetWindowThreadProcessId(GetForegroundWindow(),out uint owner);
        return owner==Environment.ProcessId;
    }
    private static bool CopyItem(bool advanced)
    {
        static Input Key(ushort key,uint flags=0)=>new()
        {
            Type=1,
            Data=new InputData {Keyboard=new KeyboardInput {Key=key,Flags=flags}}
        };
        Input[] keys=advanced
            ? [Key(0x11),Key(0x12),Key(0x43),Key(0x43,2),Key(0x12,2),Key(0x11,2)]
            : [Key(0x11),Key(0x43),Key(0x43,2),Key(0x11,2)];
        return SendInput((uint)keys.Length,keys,Marshal.SizeOf<Input>())==keys.Length;
    }
    private void RestoreGameFocusIfIdle(long now)
    {
        if(window || Core.IsSettingsMenuOpen || lastGameWindow==0 || now<nextFocusRestore)return;
        if(!OverlayFocused())return;
        if(Down(0x01) || Down(0x02) || quickComboOpen || ImGui.GetIO().WantTextInput || ImGui.IsAnyItemActive())return;
        nextFocusRestore=now+150;
        SetForegroundWindow(lastGameWindow);
    }
    private void CloseQuick(bool restoreGame)
    {
        visible=false;
        quickInteracted=false;
        quickPositioned=false;
        quickHasRect=false;
        quickHovered=false;
        quickComboOpen=false;
        if(restoreGame && !window && !Core.IsSettingsMenuOpen && OverlayFocused() && lastGameWindow!=0)
            SetForegroundWindow(lastGameWindow);
    }
    private void ResetQuick()
    {
        visible=armed=false;
        quickInteracted=quickPositioned=quickHasRect=quickHovered=quickComboOpen=false;
        held=HotkeyDown();
        copyReleaseDeadline=0;
        pendingClipboardSeq=0;
        savedClipboard=null;
        leftMouseHeld=Down(0x01);
        escHeld=Down(0x1B);
        sequence=GetClipboardSequenceNumber();
    }
    private void QuickPrice()
    {
        if(!preferences.QuickOverlay)return;
        bool gameFocus=Core.Process.Foreground;
        if(gameFocus)lastGameWindow=GetForegroundWindow();
        bool keepOpen=gameFocus || (visible && OverlayFocused());
        if(!keepOpen){ResetQuick();return;}

        bool leftMouseDown=Down(0x01);
        bool leftClicked=leftMouseDown && !leftMouseHeld;
        leftMouseHeld=leftMouseDown;
        bool escDown=Down(0x1B);
        bool escPressed=escDown && !escHeld;
        escHeld=escDown;

        long now=Environment.TickCount64;
        uint current=GetClipboardSequenceNumber();
        bool pressed=gameFocus && HotkeyDown();
        if(pressed && !held)
        {
            anchor=ImGui.GetMousePos();
            if(IsNativeCopy)
            {
                armed=true;
                readUntil=now+1200;
            }
            else
            {
                armed=false;
                copyWindow=GetForegroundWindow();
                copyReleaseDeadline=now+2500;
            }
        }
        held=pressed;
        if(copyReleaseDeadline!=0)
        {
            if(now>copyReleaseDeadline || escPressed || leftClicked)
                copyReleaseDeadline=0;
            else if(!Down(preferences.Hotkey) && CurrentModifiers()==0 && !WindowsKeyDown())
            {
                copyReleaseDeadline=0;
                if(copyWindow!=0 && GetForegroundWindow()==copyWindow && Core.Process.Foreground)
                {
                    if(preferences.RestoreClipboard)
                    {
                        try{savedClipboard=ImGui.GetClipboardText();}
                        catch{savedClipboard=null;}
                    }
                    sequence=current;
                    armed=CopyItem(advanced:true);
                    readUntil=now+1200;
                    if(!armed){savedClipboard=null;Report("could not send copy hotkey");}
                }
            }
        }
        if(now>readUntil){armed=false;savedClipboard=null;}

        // In native Ctrl+C mode, watch clipboard sequence directly while PoE2 is focused
        // so fast taps and Ctrl+Alt+C copies are never missed between frames.
        bool canWatchClipboard=gameFocus && (IsNativeCopy || armed);
        if(canWatchClipboard && current!=sequence)
        {
            if(pendingClipboardSeq!=current)
            {
                pendingClipboardSeq=current;
                pendingClipboardUntil=now+400;
                anchor=ImGui.GetMousePos();
            }
            string text="";
            bool readOk=false;
            try
            {
                text=ImGui.GetClipboardText();
                readOk=!string.IsNullOrEmpty(text);
            }
            catch { readOk=false; }

            if(readOk)
            {
                sequence=current;
                pendingClipboardSeq=0;
                bool wasCustom=!IsNativeCopy && armed;
                armed=false;
                if(wasCustom && savedClipboard!=null)
                {
                    try
                    {
                        ImGui.SetClipboardText(savedClipboard);
                        sequence=GetClipboardSequenceNumber();
                    }
                    catch{}
                    savedClipboard=null;
                }
                if(Localization.LooksLikeItemText(text))
                {
                    Import(false,text);
                    visible=true;
                    quickInteracted=false;
                    quickPositioned=false;
                    quickHasRect=false;
                    until=now+8000;
                }
            }
            else if(now>=pendingClipboardUntil)
            {
                sequence=current;
                pendingClipboardSeq=0;
                armed=false;
                savedClipboard=null;
            }
        }
        else if(!canWatchClipboard)
        {
            sequence=current;
            pendingClipboardSeq=0;
        }
        if(!visible)return;

        if(escPressed && !ImGui.GetIO().WantTextInput)
        {
            CloseQuick(restoreGame:true);
            return;
        }
        var mouse=ImGui.GetMousePos();
        bool mouseInside=quickHasRect && mouse.X>=quickRectMin.X && mouse.X<=quickRectMax.X
            && mouse.Y>=quickRectMin.Y && mouse.Y<=quickRectMax.Y;
        if(mouseInside || quickHovered || quickComboOpen || ImGui.IsAnyItemActive())
            quickInteracted=true;
        if(leftClicked && !mouseInside && !quickHovered && !quickComboOpen)
        {
            CloseQuick(restoreGame:true);
            return;
        }
        if(!quickInteracted)
        {
            if(pending!=null)until=now+8000;
            else if(now>=until){CloseQuick(restoreGame:true);return;}
        }
        DrawQuickCard();
        RestoreGameFocusIfIdle(now);
    }
}
