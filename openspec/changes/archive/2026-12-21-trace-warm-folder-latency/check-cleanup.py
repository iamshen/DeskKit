import runpy,sys,tempfile,time
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0,"tests/smoke")
fixture=runpy.run_path("tests/smoke/minimal-fence-residency.py")["portable_fixture"]
app=Path(sys.argv[1])
cleanup=tempfile.TemporaryDirectory.cleanup
calls=0
def locked_once(holder):
    global calls
    calls += 1
    if calls == 1:
        raise PermissionError("test")
    cleanup(holder)
with patch.object(tempfile.TemporaryDirectory, "cleanup",locked_once):
    with fixture(app) as (copy,*_):
        assert copy.exists()
    assert not copy.exists() and calls == 2
print("PASS temporary lock retried")
with patch.object(tempfile.TemporaryDirectory, "cleanup",side_effect=PermissionError("persistent")), patch.object(time,"monotonic",side_effect=[1,5]):
    try:
        with fixture(app):
            pass
    except PermissionError as error:
        assert str(error)=="persistent"
    else:
        raise AssertionError("permanent lock swallowed")
print("PASS permanent lock propagated")
