/ Type char -> full name mapping
typeMap:"bgxhijefcspmdznuvt "!`boolean`guid`byte`short`int`long`real`float`char`symbol`timestamp`month`date`datetime`timespan`minute`second`time`mixed;

/ Recursively discover all tables and column metadata across IPC handles
/ @param handles - list of IPC handles (e.g. `hopen each 5000 5001 5002)
/ @return table with columns: handles, tables, columns, shortType, longType
discoverTables:{[handles]
  if[0=count handles;
    :([]handles:`int$();tables:`$();columns:`$();shortType:"";longType:`$())];
  h:first handles;
  tbls:h"tables[]";
  res:raze {[h;t]
    m:h(`meta;t);
    ([]handles:count[m]#h;tables:count[m]#enlist t;columns:m`c;shortType:m`t;longType:typeMap m`t)
  }[h;] each tbls;
  res,discoverTables[1_ handles]
 }

/ Usage:
/ handles:`hopen each 5000 5001 5002
/ discoverTables handles
