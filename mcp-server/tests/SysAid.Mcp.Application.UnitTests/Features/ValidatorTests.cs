using System.Text.Json;
using SysAid.Mcp.Application.Features.Categories;
using SysAid.Mcp.Application.Features.KnowledgeBase;
using SysAid.Mcp.Application.Features.ServiceRecords;
using SysAid.Mcp.Application.Features.Users;
using SysAid.Mcp.Contracts.Categories;
using SysAid.Mcp.Contracts.KnowledgeBase;
using SysAid.Mcp.Contracts.ServiceRecords;
using SysAid.Mcp.Contracts.Users;

namespace SysAid.Mcp.Application.UnitTests.Features;

public sealed class ValidatorTests
{
    [Theory]
    [InlineData(100, 0, true)]
    [InlineData(101, 0, false)]
    [InlineData(0, 0, false)]
    [InlineData(10, -1, false)]
    public void ListServiceRecords_Paging_ExpectLimitUpTo100(int limit, int offset, bool valid)
    {
        var query = new ListServiceRecordsQuery { Limit = limit, Offset = offset };

        Assert.Equal(valid, new ListServiceRecordsQueryValidator().Validate(query).IsValid);
    }

    [Theory]
    [InlineData("status", true)]
    [InlineData("query", false)]
    [InlineData("limit", false)]
    [InlineData("a&b", false)]
    public void ListServiceRecords_FilterNames_ExpectFieldNamesOnly(string filter, bool valid)
    {
        var query = new ListServiceRecordsQuery { Filters = new Dictionary<string, string> { [filter] = "1" } };

        Assert.Equal(valid, new ListServiceRecordsQueryValidator().Validate(query).IsValid);
    }

    [Theory]
    [InlineData("title", 1, true)]
    [InlineData("version", 1, false)]
    [InlineData("title", 0, false)]
    [InlineData("unknownField", 1, false)]
    public void UpdateServiceRecord_FieldsAndVersion_ExpectKnownFieldsAndVersion(string field, int version, bool valid)
    {
        var command = new UpdateServiceRecordCommand { Id = 1, Version = version, Fields = Fields((field, "x")) };

        Assert.Equal(valid, new UpdateServiceRecordCommandValidator().Validate(command).IsValid);
    }

    [Theory]
    [InlineData("\"jdoe\"", true)]
    [InlineData("null", true)]
    [InlineData("12", false)]
    public void UpdateServiceRecord_Assignee_ExpectUsernameOrNull(string assigneeJson, bool valid)
    {
        var fields = new Dictionary<string, JsonElement> { ["assignee"] = JsonDocument.Parse(assigneeJson).RootElement.Clone() };
        var command = new UpdateServiceRecordCommand { Id = 1, Version = 1, Fields = fields };

        Assert.Equal(valid, new UpdateServiceRecordCommandValidator().Validate(command).IsValid);
    }

    [Theory]
    [InlineData("incident", true)]
    [InlineData("task", false)]
    public void CreateServiceRecord_Type_ExpectKnownTypes(string type, bool valid)
    {
        var command = new CreateServiceRecordCommand { Type = type, Data = Fields(("title", "x")) };

        Assert.Equal(valid, new CreateServiceRecordCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public void CreateUser_WithoutFirstName_ExpectInvalid()
    {
        var command = new CreateUserCommand { Kind = UserKind.Agent, Fields = Fields(("userName", "jdoe")) };

        Assert.False(new CreateUserCommandValidator().Validate(command).IsValid);
    }

    [Theory]
    [InlineData("initialPassword")]
    [InlineData("permissionType")]
    [InlineData("groups")]
    public void CreateUser_LeftOutFields_ExpectInvalid(string field)
    {
        var command = new CreateUserCommand { Kind = UserKind.Agent, Fields = Fields(("userName", "jdoe"), ("firstName", "J"), (field, "x")) };

        Assert.False(new CreateUserCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public void CreateCategory_ThirdLevelWithoutSubcategory_ExpectInvalid()
    {
        var command = new CreateCategoryCommand { Name = "Hardware", ThirdLevelCategory = "Mouse" };

        Assert.False(new CreateCategoryCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public void CreateKbArticle_EnableExpireWithoutDate_ExpectInvalid()
    {
        var command = new CreateKbArticleCommand { Title = "T", Answer = "A", EnableExpire = true };

        Assert.False(new CreateKbArticleCommandValidator().Validate(command).IsValid);
    }

    private static Dictionary<string, JsonElement> Fields(params (string Name, string Value)[] fields)
        => fields.ToDictionary(field => field.Name, field => JsonSerializer.SerializeToElement(field.Value));
}
