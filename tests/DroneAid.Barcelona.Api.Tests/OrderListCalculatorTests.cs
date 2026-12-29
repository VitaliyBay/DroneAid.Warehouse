using DroneAid.Barcelona.Api.Inventory;

namespace DroneAid.Barcelona.Api.Tests;

public sealed class OrderListCalculatorTests
{
    private static OrderListPart FlightControllers(long quantity) =>
        new(DroneBuildConfigurations.FlightController, DroneBuildConfigurations.FlightControllerModel, quantity);

    private static OrderListPart SpeedControllers(long quantity) =>
        new(DroneBuildConfigurations.SpeedController, DroneBuildConfigurations.SpeedControllerModel, quantity);

    private static OrderListPart Propellers(long quantity) =>
        new(DroneBuildConfigurations.Propeller, DroneBuildConfigurations.PropellerModel, quantity);

    [Fact]
    public void Nothing_to_count_gives_an_empty_list() => Assert.Empty(OrderListCalculator.Calculate([]));

    [Fact]
    public void The_same_name_and_model_become_one_line_ignoring_case_and_outer_spaces()
    {
        var item = Assert.Single(OrderListCalculator.Calculate([new("Motor", "3115 900KV", 4), new(" motor ", "3115 900kv ", 4)]));

        Assert.Equal(("Motor", "3115 900KV", OrderUnit.Piece, 8L), (item.Name, item.Model, item.Unit, item.Quantity));
    }

    [Fact]
    public void Different_models_stay_apart_but_next_to_each_other()
    {
        var items = OrderListCalculator.Calculate([new("Receiver", "BR4", 1), new("Servo", "Emax", 1), new("Receiver", "ELRS915", 1)]);

        Assert.Equal(["BR4", "ELRS915", "Emax"], items.Select(item => item.Model));
    }

    [Fact]
    public void A_missing_and_a_blank_model_are_the_same_line_without_a_model()
    {
        var item = Assert.Single(OrderListCalculator.Calculate([new("Battery", null, 1), new("Battery", " ", 1)]));

        Assert.Null(item.Model);
        Assert.Equal(2, item.Quantity);
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(12, 3)]
    public void Propellers_are_bought_in_packs_of_four_rounded_up(long pieces, long packs)
    {
        var item = Assert.Single(OrderListCalculator.Calculate([Propellers(pieces)]));

        Assert.Equal((OrderUnit.Pack, packs), (item.Unit, item.Quantity));
        Assert.Equal(pieces, Assert.Single(item.Parts).Quantity);
    }

    [Theory]
    [InlineData(3, 3, 3)]
    [InlineData(3, 2, 3)]
    [InlineData(1, 2, 2)]
    public void The_stack_kit_covers_its_most_needed_part(long flightControllers, long speedControllers, long kits)
    {
        var item = Assert.Single(OrderListCalculator.Calculate([FlightControllers(flightControllers), SpeedControllers(speedControllers)]));

        Assert.Equal(("Stack DIY Kit", OrderUnit.Kit, kits), (item.Name, item.Unit, item.Quantity));
        Assert.Equal([flightControllers, speedControllers], item.Parts.Select(part => part.Quantity));
    }

    [Fact]
    public void Another_model_of_a_kit_part_is_bought_by_the_piece()
    {
        var items = OrderListCalculator.Calculate([FlightControllers(1), new(DroneBuildConfigurations.SpeedController, "Other 60A", 1)]);

        Assert.Equal([OrderUnit.Kit, OrderUnit.Piece], items.Select(item => item.Unit));
        Assert.Single(items[0].Parts);
    }

    [Fact]
    public void Very_large_quantities_do_not_overflow()
    {
        var item = Assert.Single(OrderListCalculator.Calculate([new("Screw", null, int.MaxValue), new("Screw", null, int.MaxValue)]));

        Assert.Equal(2L * int.MaxValue, item.Quantity);
    }
}
