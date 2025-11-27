using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;

namespace DataImporter.Loaders
{
    // This class demonstrates how to use the FastTypeConverter efficiently within your loop logic.
    public static class DataReaderExtensions
    {
        // Helper class to store the "plan" for a column before processing rows
        private class ColumnMappingPlan
        {
            public DataColumn TargetColumn;
            public int SourceOrdinal;
            public FastTypeConverter.ConverterFunc Converter;
            public object DefaultValue;
            public bool AllowDbNull;
            public int MaxLength;
        }

        public static IDataReader CoerceColumnsToSchemaEfficiently(this IDataReader reader, DataTable structureTable, FastTypeConverter typeConverter, CultureInfo culture)
        {
            if (structureTable == null) return reader;

            // 1. PRE-CALCULATION PHASE
            // We build a plan ONCE. We do not look up types or dictionary keys inside the row loop.
            var columnPlans = new List<ColumnMappingPlan>();

            foreach (DataColumn column in structureTable.Columns)
            {
                // Find source index
                int ordinal = -1;
                try { ordinal = reader.GetOrdinal(column.ColumnName); } catch { }

                // Only add to plan if column exists in source
                if (ordinal >= 0)
                {
                    // Resolve the converter delegate NOW
                    var converterFunc = typeConverter.GetConverter(column.DataType);
                    
                    // Cache the default value NOW (avoiding Activator.CreateInstance in loop)
                    var defaultVal = typeConverter.GetDefaultValue(column.DataType);

                    columnPlans.Add(new ColumnMappingPlan
                    {
                        TargetColumn = column,
                        SourceOrdinal = ordinal,
                        Converter = converterFunc,
                        DefaultValue = defaultVal,
                        AllowDbNull = column.AllowDBNull,
                        MaxLength = column.MaxLength
                    });
                }
            }

            // Define the transformation function using the Pre-Calculated Plan
            Func<IDataRecord, object> rowTransformer = (dr) =>
            {
                // Note: This logic assumes you are building a new row or list of objects
                // Ideally, your 'ReshapeDataReader' or target list populator would iterate the 'columnPlans'
                // Here is the logic for a single cell transformation:
                
                // Example: Transform a specific cell based on the plan
                // In reality, your ReshapeDataReader would take 'columnPlans' as a constructor argument
                return null; 
            };

            // Return your custom reader, passing the optimized plans
            // return new ReshapeDataReader(reader, columnPlans);
            return reader; // Placeholder
        }

        // This method mimics your current 'CoerceString' but uses the plan approach
        public static object ConvertCellFast(string rawValue, ColumnMappingPlan plan, CultureInfo culture, out string warning)
        {
            warning = null;

            // 1. Handle Null/Empty
            if (string.IsNullOrEmpty(rawValue))
            {
                if (plan.AllowDbNull) return DBNull.Value;
                
                warning = $"{plan.TargetColumn.ColumnName} does not allow NULL. Returning default.";
                return plan.DefaultValue; // Pre-calculated default
            }

            // 2. Handle String Truncation (Specific to String type)
            if (plan.TargetColumn.DataType == typeof(string))
            {
                if (plan.MaxLength > 0 && rawValue.Length > plan.MaxLength)
                {
                    warning = $"Truncated from {rawValue.Length} to {plan.MaxLength}.";
                    return rawValue.Substring(0, plan.MaxLength);
                }
                return rawValue;
            }

            // 3. Execute the cached delegate
            if (plan.Converter(rawValue, culture, out object result, out string error))
            {
                return result;
            }

            // 4. Failure fallback
            warning = $"{error} Returning default.";
            return plan.DefaultValue;
        }
    }
}