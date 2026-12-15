using CarryBridge.Api;
using Xunit;
namespace CarryBridge.Tests;
public class RequestStages {
    [Theory]
    [InlineData("Pending",true,false,"Accepted")]
    [InlineData("Pending",true,true,null)]
    [InlineData("Accepted",true,true,"Confirmed")]
    [InlineData("Accepted",true,false,null)]
    [InlineData("Pending",false,false,"Rejected")]
    [InlineData("Accepted",false,false,"Rejected")]
    [InlineData("Rejected",true,true,null)]
    [InlineData("Confirmed",true,true,null)]
    public void OnlyExplicitTransitionsAdvance(string status,bool accept,bool final,string? expected) =>
        Assert.Equal(expected,BookingApi.NextStatus(status,accept,final));
}
