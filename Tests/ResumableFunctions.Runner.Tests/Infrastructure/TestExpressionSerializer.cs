using System.Linq.Expressions;

namespace ResumableFunctions.Runner.Tests.Infrastructure
{
    /// <summary>
    /// In-memory expression serializer for testing (expressions are kept in memory)
    /// </summary>
    internal class TestExpressionSerializer : ResumableFunctions.Abstraction.Helpers.IExpressionSerializer
    {
        public object Serialize(LambdaExpression expression)
        {
            return expression;
        }

        public LambdaExpression Deserialize(object serializedExpression)
        {
            return serializedExpression as LambdaExpression;
        }
    }
}
