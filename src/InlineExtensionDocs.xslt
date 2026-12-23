<?xml version="1.0" encoding="utf-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
    <xsl:output method="xml" indent="no" encoding="utf-8"/>

    <xsl:key name="member" match="member" use="@name"/>

    <xsl:template match="@* | node()">
        <xsl:copy>
            <xsl:apply-templates select="@* | node()"/>
        </xsl:copy>
    </xsl:template>

    <xsl:template match="member[inheritdoc[contains(@cref, '&lt;G&gt;$') and key('member', @cref)]]">
        <xsl:copy>
            <xsl:copy-of select="@*"/>
            <!-- shortcut: matches the receiver's docs by grouping type only. Give static members or a second block on the same receiver type their own match. -->
            <xsl:variable name="hash" select="substring-before(substring-after(inheritdoc/@cref, '&lt;G&gt;$'), '.')"/>
            <xsl:variable name="block" select="concat('T:', substring(substring-before(inheritdoc/@cref, '&lt;G&gt;$'), 3), '&lt;G&gt;$', $hash, '.&lt;M&gt;$')"/>
            <xsl:copy-of select="/doc/members/member[starts-with(@name, $block)]/node()"/>
            <xsl:copy-of select="key('member', inheritdoc/@cref)/node()"/>
            <xsl:apply-templates select="*[not(self::inheritdoc)]"/>
        </xsl:copy>
    </xsl:template>
</xsl:stylesheet>
