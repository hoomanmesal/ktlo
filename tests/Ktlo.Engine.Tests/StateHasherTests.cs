using Ktlo.Engine;

public class StateHasherTests
{
    [Fact] public void Fnv1a_matches_reference_value_for_abc()
    {
        var h = new StateHasher(); h.Add("abc");            // bytes 61 62 63 00
        var raw = new StateHasher(); foreach (var b in "abc"u8) raw.AddByte(b);
        Assert.Equal(0xE71FA2190541574BUL, raw.Value);       // AddByte is internal, visible to tests
        Assert.NotEqual(raw.Value, h.Value);
    }

    [Fact] public void Order_matters() { var a = new StateHasher(); a.Add(1); a.Add(2); var b = new StateHasher(); b.Add(2); b.Add(1); Assert.NotEqual(a.Value, b.Value); }
}
