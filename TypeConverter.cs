using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DataImporter.Loaders
{
    /// <summary>
    /// A high-performance type converter optimized for bulk data processing.
    /// </summary>
    public class TypeConverter
    {
        // Delegate definition for conversion functions.
        // Uses 'out' parameters to avoid allocating Tuple objects on the heap.
        public delegate bool ConverterFunc(string input, CultureInfo culture, out object result, out string error);

        private readonly Dictionary<Type, ConverterFunc> _converters;
        private readonly HashSet<string> _trueStrings;
        private readonly HashSet<string> _falseStrings;

        public FastTypeConverter()
        {
            // Initialize HashSet for O(1) lookups instead of .Contains() on a List
            _trueStrings = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "true", "yes", "1", "y", "on" };
            _falseStrings = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "false", "no", "0", "n", "off" };

            _converters = new Dictionary<Type, ConverterFunc>
            {
                { typeof(int), ConvertToInt32 },
                { typeof(long), ConvertToInt64 },
                { typeof(short), ConvertToInt16 },
                { typeof(byte), ConvertToByte },
                { typeof(decimal), ConvertToDecimal },
                { typeof(double), ConvertToDouble },
                { typeof(float), ConvertToFloat },
                { typeof(bool), ConvertToBoolean },
                { typeof(DateTime), ConvertToDateTime },
                { typeof(Guid), ConvertToGuid },
                { typeof(TimeSpan), ConvertToTimeSpan },
                { typeof(string), ConvertToStringIdentity } 
            };
        }

        /// <summary>
        /// Retrieves the specific converter delegate for a type.
        /// Call this ONCE per column, not per row.
        /// </summary>
        public ConverterFunc GetConverter(Type targetType)
        {
            if (_converters.TryGetValue(targetType, out var converter))
            {
                return converter;
            }
            
            // Fallback for types not explicitly handled (enums, etc.)
            // We create a closure here to capture the targetType
            return (string input, CultureInfo culture, out object res, out string err) => 
            {
                try
                {
                    res = Convert.ChangeType(input, targetType, culture);
                    err = null;
                    return true;
                }
                catch (Exception ex)
                {
                    res = GetDefaultValue(targetType);
                    err = $"Fallback conversion failed: {ex.Message}";
                    return false;
                }
            };
        }

        public object GetDefaultValue(Type t)
        {
            if (t.IsValueType)
                return Activator.CreateInstance(t); // Cached mostly by .NET internals
            return null;
        }

        // --- Converters ---

        private bool ConvertToStringIdentity(string input, CultureInfo culture, out object result, out string error)
        {
            result = input;
            error = null;
            return true;
        }

        private bool ConvertToInt32(string input, CultureInfo culture, out object result, out string error)
        {
            if (int.TryParse(input, NumberStyles.Any, culture, out int intVal))
            {
                result = intVal;
                error = null;
                return true;
            }
            // Handle "1.00" cases
            if (TryConvertFloatingPointToInteger(input, culture, out intVal))
            {
                result = intVal;
                error = null;
                return true;
            }
            result = 0;
            error = $"Value '{input}' is not a valid Int32.";
            return false;
        }

        private bool ConvertToInt64(string input, CultureInfo culture, out object result, out string error)
        {
            if (long.TryParse(input, NumberStyles.Any, culture, out long longVal))
            {
                result = longVal;
                error = null;
                return true;
            }
            // Handle "1.00" cases
            if (double.TryParse(input, NumberStyles.Any, culture, out double dblVal) && IsInteger(dblVal))
            {
                result = (long)dblVal;
                error = null;
                return true;
            }
            result = 0L;
            error = $"Value '{input}' is not a valid Int64.";
            return false;
        }

        private bool ConvertToInt16(string input, CultureInfo culture, out object result, out string error)
        {
            if (short.TryParse(input, NumberStyles.Any, culture, out short shortVal))
            {
                result = shortVal;
                error = null;
                return true;
            }
            // Handle "1.00" cases
            if (double.TryParse(input, NumberStyles.Any, culture, out double dblVal) && IsInteger(dblVal) && dblVal >= short.MinValue && dblVal <= short.MaxValue)
            {
                result = (short)dblVal;
                error = null;
                return true;
            }
            result = (short)0;
            error = $"Value '{input}' is not a valid Int16.";
            return false;
        }

        private bool ConvertToByte(string input, CultureInfo culture, out object result, out string error)
        {
            if (byte.TryParse(input, NumberStyles.Any, culture, out byte byteVal))
            {
                result = byteVal;
                error = null;
                return true;
            }
            // Handle "1.00" cases
            if (double.TryParse(input, NumberStyles.Any, culture, out double dblVal) && IsInteger(dblVal) && dblVal >= byte.MinValue && dblVal <= byte.MaxValue)
            {
                result = (byte)dblVal;
                error = null;
                return true;
            }
            result = (byte)0;
            error = $"Value '{input}' is not a valid Byte.";
            return false;
        }

        private bool ConvertToDecimal(string input, CultureInfo culture, out object result, out string error)
        {
            if (decimal.TryParse(input, NumberStyles.Any, culture, out decimal val))
            {
                result = val;
                error = null;
                return true;
            }
            result = 0m;
            error = $"Value '{input}' is not a valid Decimal.";
            return false;
        }

        private bool ConvertToDouble(string input, CultureInfo culture, out object result, out string error)
        {
            if (double.TryParse(input, NumberStyles.Any, culture, out double val))
            {
                result = val;
                error = null;
                return true;
            }
            result = 0d;
            error = $"Value '{input}' is not a valid Double.";
            return false;
        }

        private bool ConvertToFloat(string input, CultureInfo culture, out object result, out string error)
        {
            if (float.TryParse(input, NumberStyles.Any, culture, out float val))
            {
                result = val;
                error = null;
                return true;
            }
            result = 0f;
            error = $"Value '{input}' is not a valid Float.";
            return false;
        }

        private bool ConvertToBoolean(string input, CultureInfo culture, out object result, out string error)
        {
            if (bool.TryParse(input, out bool val))
            {
                result = val;
                error = null;
                return true;
            }

            // Using HashSet for O(1) lookup
            if (_trueStrings.Contains(input))
            {
                result = true;
                error = null;
                return true;
            }
            if (_falseStrings.Contains(input))
            {
                result = false;
                error = null;
                return true;
            }

            result = false;
            error = $"Value '{input}' could not be parsed as boolean.";
            return false;
        }

        private bool ConvertToDateTime(string input, CultureInfo culture, out object result, out string error)
        {
            if (DateTime.TryParse(input, culture, DateTimeStyles.None, out DateTime val))
            {
                result = val;
                error = null;
                return true;
            }
            result = DateTime.MinValue;
            error = $"Value '{input}' could not be parsed as DateTime.";
            return false;
        }

        private bool ConvertToGuid(string input, CultureInfo culture, out object result, out string error)
        {
            if (Guid.TryParse(input, out Guid val))
            {
                result = val;
                error = null;
                return true;
            }
            result = Guid.Empty;
            error = $"Value '{input}' could not be parsed as Guid.";
            return false;
        }

        private bool ConvertToTimeSpan(string input, CultureInfo culture, out object result, out string error)
        {
            if (TimeSpan.TryParse(input, culture, out TimeSpan val))
            {
                result = val;
                error = null;
                return true;
            }
            result = TimeSpan.Zero;
            error = $"Value '{input}' could not be parsed as TimeSpan.";
            return false;
        }

        // --- Helpers ---

        /// <summary>
        /// Logic to handle cases where data source provides "1.0" or "1.00" for an integer field.
        /// </summary>
        private static bool TryConvertFloatingPointToInteger(string input, CultureInfo culture, out int result)
        {
            if (double.TryParse(input, NumberStyles.Any, culture, out double dblVal))
            {
                // Check if it is actually an integer (no decimal part) and within Int32 range
                if (IsInteger(dblVal) && dblVal >= int.MinValue && dblVal <= int.MaxValue)
                {
                    result = (int)dblVal;
                    return true;
                }
            }
            result = 0;
            return false;
        }

        private static bool IsInteger(double d)
        {
            return Math.Abs(d % 1) <= (Double.Epsilon * 100);
        }
    }
}