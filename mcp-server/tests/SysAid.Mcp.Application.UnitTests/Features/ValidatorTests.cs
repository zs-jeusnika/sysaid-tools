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
    [InlineData("assignee", "\"jdoe\"", true)]
    [InlineData("assignee", "null", true)]
    [InlineData("assignee", "12", false)]
    [InlineData("assignedGroup", "\"Support\"", true)]
    [InlineData("primaryCategory", "12", true)]
    [InlineData("primaryCategory", "null", true)]
    [InlineData("primaryCategory", "\"Hardware\"", false)]
    [InlineData("thirdLevelCategory", "\"Mouse\"", false)]
    [InlineData("status", "\"Open\"", false)]
    [InlineData("status", "1.5", false)]
    [InlineData("dueDate", "\"2026-12-31T10:00:00Z\"", true)]
    [InlineData("dueDate", "\"next week\"", false)]
    [InlineData("title", "null", false)]
    [InlineData("customColumnsFields", "{\"c1\":1}", true)]
    [InlineData("customColumnsFields", "\"c1\"", false)]
    public void UpdateServiceRecord_FieldValue_ExpectReferenceType(string field, string valueJson, bool valid)
    {
        var command = new UpdateServiceRecordCommand { Id = 1, Version = 1, Fields = Json((field, valueJson)) };

        Assert.Equal(valid, new UpdateServiceRecordCommandValidator().Validate(command).IsValid);
    }

    [Theory]
    [InlineData("supervisorLevel", "\"department\"", true)]
    [InlineData("supervisorLevel", "\"manager\"", false)]
    [InlineData("companyId", "3", true)]
    [InlineData("companyId", "\"Acme\"", false)]
    [InlineData("isDisabled", "\"yes\"", false)]
    [InlineData("managerId", "null", false)]
    [InlineData("lastName", "\"0123456789012345678901234567890123456789012345678901234567890123\"", true)]
    [InlineData("lastName", "\"01234567890123456789012345678901234567890123456789012345678901234\"", false)]
    public void UpdateUser_FieldValue_ExpectReferenceType(string field, string valueJson, bool valid)
    {
        var command = new UpdateUserCommand { Kind = UserKind.EndUser, Id = 1, Version = 1, Fields = Json((field, valueJson)) };

        Assert.Equal(valid, new UpdateUserCommandValidator().Validate(command).IsValid);
    }

    [Theory]
    [InlineData("incident", true)]
    [InlineData("Incident", true)]
    [InlineData("REQUEST", true)]
    [InlineData("1", true)]
    [InlineData("10", true)]
    [InlineData("6", true)]
    [InlineData("4", true)]
    [InlineData("2", false)]
    [InlineData("task", false)]
    public void ListServiceRecords_SrType_ExpectNamesInAnyCaseOrIds(string srType, bool valid)
    {
        var query = new ListServiceRecordsQuery { SrTypes = [srType] };

        Assert.Equal(valid, new ListServiceRecordsQueryValidator().Validate(query).IsValid);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(new[] { "incident", "change" }, true)]
    [InlineData(new string[0], false)]
    [InlineData(new[] { "Incident" }, false)]
    [InlineData(new[] { "1" }, false)]
    public void CreateCategory_SrTypes_ExpectLowercaseEnumAndNotEmptyWhenSent(string[]? srTypes, bool valid)
    {
        var command = new CreateCategoryCommand { Name = "Hardware", SrTypes = srTypes };

        Assert.Equal(valid, new CreateCategoryCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public void CreateKbArticle_KeywordsLongerThan255Together_ExpectInvalid()
    {
        var command = new CreateKbArticleCommand { Title = "T", Answer = "A", Keywords = [new string('k', 200), new string('k', 55)] };

        Assert.False(new CreateKbArticleCommandValidator().Validate(command).IsValid);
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

    private static Dictionary<string, JsonElement> Json(params (string Name, string ValueJson)[] fields)
        => fields.ToDictionary(field => field.Name, field => JsonDocument.Parse(field.ValueJson).RootElement.Clone());

    private static Dictionary<string, JsonElement> Fields(params (string Name, string Value)[] fields)
        => fields.ToDictionary(field => field.Name, field => JsonSerializer.SerializeToElement(field.Value));
}
