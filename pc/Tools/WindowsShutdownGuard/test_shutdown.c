#define UNICODE
#define _UNICODE
#include <windows.h>
#include <stdio.h>
static int object_calls, destroyed;
static LRESULT CALLBACK original(HWND w,UINT m,WPARAM a,LPARAM b) {
 if(m==WM_GETOBJECT){object_calls++;return 42;}
 if(m==WM_APP+3)return 55;
 if(m==WM_NCDESTROY)destroyed++;
 return DefWindowProcW(w,m,a,b);
}
int main(int argc,char **argv) {
 typedef LONG (*Fn)(void);
 WNDCLASSW wc={0};HWND w;HMODULE module;Fn prepare,count,blocked;int checks=0;
 #define CHECK(x) do{checks++;if(!(x)){printf("FAIL %d: %s\n",checks,#x);return 1;}}while(0)
 CHECK(argc==2);module=LoadLibraryA(argv[1]);CHECK(module!=NULL);
 prepare=(Fn)GetProcAddress(module,"MoonlitPrepareWindowsShutdown");count=(Fn)GetProcAddress(module,"MoonlitShutdownGuardWindowCount");blocked=(Fn)GetProcAddress(module,"MoonlitShutdownBlockedRequests");CHECK(prepare&&count&&blocked);
 wc.lpfnWndProc=original;wc.hInstance=GetModuleHandleW(NULL);wc.lpszClassName=L"UnityWndClass";CHECK(RegisterClassW(&wc)!=0);
 w=CreateWindowW(wc.lpszClassName,L"Isolated shutdown fixture",WS_OVERLAPPEDWINDOW,0,0,100,100,NULL,NULL,wc.hInstance,NULL);CHECK(w!=NULL);
 CHECK(SendMessageW(w,WM_GETOBJECT,0,-25)==42&&object_calls==1);
 CHECK(SendMessageW(w,WM_APP+3,0,0)==55);
 CHECK(prepare()==0&&count()==1);
 CHECK(SendMessageW(w,WM_GETOBJECT,0,-25)==0&&object_calls==1&&blocked()==1);
 CHECK(SendMessageW(w,WM_APP+3,0,0)==55);
 CHECK(prepare()==0&&count()==1);
 CHECK(FreeLibrary(module));
 CHECK(SendMessageW(w,WM_GETOBJECT,0,-25)==0&&blocked()==2);
 CHECK(DestroyWindow(w));CHECK(destroyed==1&&!IsWindow(w));
 CHECK(UnregisterClassW(wc.lpszClassName,wc.hInstance));
 printf("{\"passed\":true,\"checks\":%d,\"scope\":\"active accessibility retained; shutdown requests blocked; unrelated messages and destruction forwarded; repeated shutdown and native module pin verified\"}\n",checks);
 return 0;
}
