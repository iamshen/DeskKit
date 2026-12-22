import ctypes as c, sys, os
assert os.environ["USERNAME"] == "WDAGUtilityAccount"
u=c.windll.user32
n,m=c.c_uint(),c.c_uint()
def check(code):
    if code:
        print("Display scaling unavailable",code)
        sys.exit(1)
check(u.GetDisplayConfigBufferSizes(2,c.byref(n),c.byref(m)))
paths=c.create_string_buffer(128*n.value)
modes=c.create_string_buffer(128*m.value)
check(u.QueryDisplayConfig(2,c.byref(n),paths,c.byref(m),modes,None))
data=(c.c_int*8)(-3,32)
c.memmove(c.addressof(data)+8,paths,12)
check(u.DisplayConfigGetDeviceInfo(data))
print(sys.argv[1],list(data)[5:])
step=int(sys.argv[1][5:])//25-4
if data[5]+step>data[7]:sys.exit(1)
data[0],data[1],data[5]=-4,24,data[5]+step
check(u.DisplayConfigSetDeviceInfo(data))
